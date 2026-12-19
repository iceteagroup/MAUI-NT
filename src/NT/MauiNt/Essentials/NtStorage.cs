using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Maui.Storage;

namespace MauiNt.Essentials;

/// <summary>The folders and packaged files: the platform's (Android, iOS), else the desktop's standard folders.</summary>
sealed class NtFileSystem : IFileSystem
{
	readonly IFileSystem _managed = FileSystemManaged();

	// Essentials' implementation without a platform is MAUI NT's managed one (docs/PATCHES.md).
	static IFileSystem FileSystemManaged() => new FileSystemImplementation();

	static MauiNt.Platform.IPlatformFileSystem? Native => NtEssentials.Device?.FileSystem;

	public string CacheDirectory => Native?.CacheDirectory ?? _managed.CacheDirectory;

	public string AppDataDirectory => Native?.AppDataDirectory ?? _managed.AppDataDirectory;

	public Task<Stream> OpenAppPackageFileAsync(string filename)
		=> Native is { } native ? Task.FromResult(native.OpenAppPackageFile(filename)) : _managed.OpenAppPackageFileAsync(filename);

	public Task<bool> AppPackageFileExistsAsync(string filename)
		=> Native is { } native ? Task.FromResult(native.AppPackageFileExists(filename)) : _managed.AppPackageFileExistsAsync(filename);
}

/// <summary>
/// Preferences: the platform's store (SharedPreferences, NSUserDefaults, the page's localStorage), else one JSON file
/// per store in the application's data folder (written atomically). Values are kept as invariant strings, as
/// Essentials keeps them on every platform.
/// </summary>
sealed class NtPreferences(NtFileSystem fileSystem) : IPreferences
{
	readonly object _lock = new();
	readonly Dictionary<string, Dictionary<string, string>> _stores = new(StringComparer.Ordinal);

	static MauiNt.Platform.IPlatformPreferences? Native => NtEssentials.Device?.Preferences;

	public bool ContainsKey(string key, string? sharedName = null)
		=> Native is { } native ? native.ContainsKey(key, sharedName) : Read(sharedName, key) is not null;

	public void Remove(string key, string? sharedName = null)
	{
		if (Native is { } native)
		{
			native.Remove(key, sharedName);
			return;
		}
		Write(sharedName, store => store.Remove(key));
	}

	public void Clear(string? sharedName = null)
	{
		if (Native is { } native)
		{
			native.Clear(sharedName);
			return;
		}
		Write(sharedName, store => store.Clear());
	}

	public void Set<T>(string key, T value, string? sharedName = null)
	{
		var text = ToText(value);
		if (Native is { } native)
		{
			native.Set(key, text, sharedName);
			return;
		}
		Write(sharedName, store =>
		{
			if (text is null)
				store.Remove(key);
			else
				store[key] = text;
		});
	}

	public T Get<T>(string key, T defaultValue, string? sharedName = null)
	{
		var text = Native is { } native ? native.Get(key, sharedName) : Read(sharedName, key);
		if (text is null)
			return defaultValue;
		try
		{
			return FromText<T>(text, defaultValue);
		}
		catch (Exception e) when (e is FormatException or OverflowException or InvalidCastException)
		{
			return defaultValue;
		}
	}

	static string? ToText<T>(T value) => value switch
	{
		null => null,
		string s => s,
		DateTime d => d.ToBinary().ToString(CultureInfo.InvariantCulture),
		DateTimeOffset o => o.ToString("O", CultureInfo.InvariantCulture),
		bool b => b ? "true" : "false",
		IFormattable f => f.ToString(null, CultureInfo.InvariantCulture),
		_ => throw new NotSupportedException($"Preferences cannot keep a {typeof(T).Name}."),
	};

	static T FromText<T>(string text, T defaultValue)
	{
		var type = Nullable.GetUnderlyingType(typeof(T)) ?? typeof(T);
		object value = type == typeof(string) ? text
			: type == typeof(DateTime) ? DateTime.FromBinary(long.Parse(text, CultureInfo.InvariantCulture))
			: type == typeof(DateTimeOffset) ? DateTimeOffset.Parse(text, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind)
			: type == typeof(bool) ? bool.Parse(text)
			: type.IsEnum ? Enum.Parse(type, text)
			: Convert.ChangeType(text, type, CultureInfo.InvariantCulture);
		return (T)value;
	}

	string PathOf(string? sharedName)
	{
		var name = string.IsNullOrEmpty(sharedName) ? "preferences" : "preferences." + Safe(sharedName);
		return Path.Combine(fileSystem.AppDataDirectory, name + ".json");
	}

	static string Safe(string name)
	{
		var builder = new StringBuilder(name.Length);
		foreach (var c in name)
			builder.Append(char.IsLetterOrDigit(c) || c is '-' or '_' or '.' ? c : '_');
		return builder.ToString();
	}

	Dictionary<string, string> Load(string? sharedName)
	{
		var id = sharedName ?? string.Empty;
		if (_stores.TryGetValue(id, out var store))
			return store;
		store = new Dictionary<string, string>(StringComparer.Ordinal);
		try
		{
			var path = PathOf(sharedName);
			if (File.Exists(path))
				store = JsonSerializer.Deserialize(File.ReadAllText(path), NtEssentialsJson.Default.DictionaryStringString) ?? store;
		}
		catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException)
		{
		}
		_stores[id] = store;
		return store;
	}

	string? Read(string? sharedName, string key)
	{
		lock (_lock)
			return Load(sharedName).TryGetValue(key, out var value) ? value : null;
	}

	void Write(string? sharedName, Action<Dictionary<string, string>> change)
	{
		lock (_lock)
		{
			var store = Load(sharedName);
			change(store);
			var path = PathOf(sharedName);
			var temporary = path + ".tmp";
			File.WriteAllText(temporary, JsonSerializer.Serialize(store, NtEssentialsJson.Default.DictionaryStringString));
			File.Move(temporary, path, overwrite: true);
		}
	}
}

/// <summary>
/// Secure storage: the platform's (the Android Keystore, the iOS keychain), else on a desktop a file in the
/// application's data folder only its user can read, each value encrypted with AES-GCM under a key kept in the user's
/// key file (created with mode 600). That protects values from other users and from copies of the data folder alone,
/// not from the same user's processes: docs/DEVICE.md, "Secure storage".
/// </summary>
sealed class NtSecureStorage(NtFileSystem fileSystem) : ISecureStorage
{
	readonly object _lock = new();

	static MauiNt.Platform.IPlatformSecureStorage? Native => NtEssentials.Device?.SecureStorage;

	// A web page has no AES-GCM in .NET's browser runtime and no place to keep a key apart from the data.
	static void ThrowIfBrowser()
	{
		if (OperatingSystem.IsBrowser())
			throw new Microsoft.Maui.ApplicationModel.FeatureNotSupportedException("Secure storage is not available in a web page.");
	}

	public Task<string?> GetAsync(string key)
	{
		if (Native is { } native)
			return Task.FromResult(native.Get(key));
		ThrowIfBrowser();
		lock (_lock)
		{
			var store = Load();
			if (!store.TryGetValue(key, out var sealedValue))
				return Task.FromResult<string?>(null);
			try
			{
				return Task.FromResult<string?>(Open(sealedValue));
			}
			catch (Exception e) when (e is CryptographicException or FormatException)
			{
				return Task.FromResult<string?>(null);
			}
		}
	}

	public Task SetAsync(string key, string value)
	{
		ArgumentNullException.ThrowIfNull(value);
		if (Native is { } native)
		{
			native.Set(key, value);
			return Task.CompletedTask;
		}
		ThrowIfBrowser();
		lock (_lock)
		{
			var store = Load();
			store[key] = Seal(value);
			Save(store);
		}
		return Task.CompletedTask;
	}

	public bool Remove(string key)
	{
		if (Native is { } native)
			return native.Remove(key);
		ThrowIfBrowser();
		lock (_lock)
		{
			var store = Load();
			var removed = store.Remove(key);
			if (removed)
				Save(store);
			return removed;
		}
	}

	public void RemoveAll()
	{
		if (Native is { } native)
		{
			native.RemoveAll();
			return;
		}
		ThrowIfBrowser();
		lock (_lock)
			Save(new Dictionary<string, string>());
	}

	string StorePath => Path.Combine(fileSystem.AppDataDirectory, "securestorage.json");

	static string KeyPath
	{
		get
		{
			var root = Environment.GetEnvironmentVariable("XDG_CONFIG_HOME");
			if (string.IsNullOrEmpty(root))
				root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".config");
			var folder = Path.Combine(root, "maui-nt");
			Directory.CreateDirectory(folder);
			return Path.Combine(folder, "securestorage.key");
		}
	}

	static byte[] Key()
	{
		var path = KeyPath;
		if (File.Exists(path))
		{
			var existing = File.ReadAllBytes(path);
			if (existing.Length == 32)
				return existing;
		}
		var key = RandomNumberGenerator.GetBytes(32);
		WritePrivate(path, key);
		return key;
	}

	static void WritePrivate(string path, byte[] bytes)
	{
		var options = new FileStreamOptions { Mode = FileMode.Create, Access = FileAccess.Write };
		if (!OperatingSystem.IsWindows())
			options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
		using var stream = new FileStream(path, options);
		stream.Write(bytes);
	}

	static string Seal(string value)
	{
		var plain = Encoding.UTF8.GetBytes(value);
		var nonce = RandomNumberGenerator.GetBytes(12);
		var cipher = new byte[plain.Length];
		var tag = new byte[16];
		using (var aes = new AesGcm(Key(), 16))
			aes.Encrypt(nonce, plain, cipher, tag);
		return Convert.ToBase64String([.. nonce, .. tag, .. cipher]);
	}

	static string Open(string sealedValue)
	{
		var all = Convert.FromBase64String(sealedValue);
		var plain = new byte[all.Length - 28];
		using (var aes = new AesGcm(Key(), 16))
			aes.Decrypt(all.AsSpan(0, 12), all.AsSpan(28), all.AsSpan(12, 16), plain);
		return Encoding.UTF8.GetString(plain);
	}

	Dictionary<string, string> Load()
	{
		try
		{
			if (File.Exists(StorePath))
				return JsonSerializer.Deserialize(File.ReadAllText(StorePath), NtEssentialsJson.Default.DictionaryStringString) ?? [];
		}
		catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException)
		{
		}
		return [];
	}

	void Save(Dictionary<string, string> store)
		=> WritePrivate(StorePath, Encoding.UTF8.GetBytes(JsonSerializer.Serialize(store, NtEssentialsJson.Default.DictionaryStringString)));
}

[System.Text.Json.Serialization.JsonSerializable(typeof(Dictionary<string, string>))]
partial class NtEssentialsJson : System.Text.Json.Serialization.JsonSerializerContext;
