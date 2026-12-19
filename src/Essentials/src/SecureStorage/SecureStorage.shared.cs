#nullable enable
using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Maui.ApplicationModel;

namespace Microsoft.Maui.Storage
{
	/// <summary>
	/// The SecureStorage API helps securely store simple key/value pairs.
	/// </summary>
	public interface ISecureStorage
	{
		/// <summary>
		/// Gets and decrypts the value for a given key.
		/// </summary>
		/// <param name="key">The key to retrieve the value for.</param>
		/// <returns>The decrypted string value or <see langword="null"/> if a value was not found.</returns>
		Task<string?> GetAsync(string key);

		/// <summary>
		/// Sets and encrypts a value for a given key.
		/// </summary>
		/// <param name="key">The key to set the value for.</param>
		/// <param name="value">Value to set.</param>
		/// <returns>A <see cref="Task"/> object with the current status of the asynchronous operation.</returns>
		Task SetAsync(string key, string value);

		/// <summary>
		/// Removes a key and its associated value if it exists.
		/// </summary>
		/// <param name="key">The key to remove.</param>
		bool Remove(string key);

		/// <summary>
		/// Removes all of the stored encrypted key/value pairs.
		/// </summary>
		void RemoveAll();
	}

	/// <summary>
	/// Provides abstractions for the platform specific secure storage functionality for use with <see cref="ISecureStorage"/>.
	/// </summary>
	public interface IPlatformSecureStorage
	{
	}

	/// <summary>
	/// The SecureStorage API helps securely store simple key/value pairs.
	/// </summary>
	/// <remarks>
	/// <para>Each platform uses the platform provided APIs for storing data securely:</para>
	/// <list type="bullet">
	///   <item>
	///     <term>iOS</term><description>Data is stored in KeyChain. Additional information on SecAccessible at: <see cref="T:Security.SecAccessible" />.</description>
	///   </item>
	///   <item>
	///     <term>Android</term><description>Encryption keys are stored in KeyStore and encrypted data is stored in a named shared preference container (PackageId.microsoft.maui.essentials.preferences).</description>
	///   </item>
	///   <item>
	///     <term>Windows</term><description>Data is encrypted with DataProtectionProvider and stored in a named ApplicationDataContainer (with a container name of ApplicationId.microsoft.maui.essentials.preferences).</description>
	///   </item>
	/// </list>
	/// <para>NOTE: On Android devices running below API 23 (6.0 Marshmallow) there is no AES available in KeyStore.  As a best practice this API will generate an RSA/ECB/PKCS7Padding key pair stored in KeyStore (the only type supported in KeyStore by these lower API levels), which is used to wrap an AES key generated at runtime.  This wrapped key is stored in Preferences.</para>
	/// </remarks>
	public static partial class SecureStorage
	{
		/// <summary>
		/// Gets and decrypts the value for a given key.
		/// </summary>
		/// <param name="key">The key to retrieve the value for.</param>
		/// <returns>The decrypted string value or <see langword="null"/> if a value was not found.</returns>
		public static Task<string?> GetAsync(string key) =>
			Current.GetAsync(key);

		/// <summary>
		/// Sets and encrypts a value for a given key.
		/// </summary>
		/// <param name="key">The key to set the value for.</param>
		/// <param name="value">Value to set.</param>
		/// <returns>A <see cref="Task"/> object with the current status of the asynchronous operation.</returns>
		public static Task SetAsync(string key, string value) =>
			Current.SetAsync(key, value);

		/// <summary>
		/// Removes a key and its associated value if it exists.
		/// </summary>
		/// <param name="key">The key to remove.</param>
		public static bool Remove(string key) =>
			Current.Remove(key);

		/// <summary>
		/// Removes all of the stored encrypted key/value pairs.
		/// </summary>
		public static void RemoveAll() =>
			Current.RemoveAll();


		static ISecureStorage Current => Storage.SecureStorage.Default;

		static ISecureStorage? defaultImplementation;

		/// <summary>
		/// Provides the default implementation for static usage of this API.
		/// </summary>
		public static ISecureStorage Default
		{
			get
			{
				if (Volatile.Read(ref defaultImplementation) is { } current)
					return current;

				var packageName = SecureStorageImplementation.GetDefaultPackageName();
				return EssentialsImplementation.GetOrCreate(
					ref defaultImplementation,
					() => new SecureStorageImplementation(
						packageName
						));
			}
		}

		internal static void SetDefault(ISecureStorage? implementation) =>
			EssentialsImplementation.Set(ref defaultImplementation, implementation);
	}

	/// <summary>
	/// This class contains static extension methods for use with <see cref="ISecureStorage"/>.
	/// </summary>
	public static class SecureStorageExtensions
	{
	}

	partial class SecureStorageImplementation
	{
		internal SecureStorageImplementation()
			: this(GetDefaultPackageName())
		{
		}

		internal SecureStorageImplementation(
			string packageName
			)
		{
			Alias = Preferences.GetPrivatePreferencesSharedName(packageName, "preferences");
			InitializePlatform();
		}

		internal string Alias { get; }

		internal static bool UsesFileSystemAppDataDirectory =>
			false;


		partial void InitializePlatform();

		public Task<string?> GetAsync(string key)
		{
			if (string.IsNullOrWhiteSpace(key))
				throw new ArgumentNullException(nameof(key));

			return PlatformGetAsync(key);
		}

		public Task SetAsync(string key, string value)
		{
			if (string.IsNullOrWhiteSpace(key))
				throw new ArgumentNullException(nameof(key));

			if (value == null)
				throw new ArgumentNullException(nameof(value));

			return PlatformSetAsync(key, value);
		}

		public bool Remove(string key)
			=> PlatformRemove(key);

		public void RemoveAll()
			=> PlatformRemoveAll();

		internal static string GetDefaultPackageName()
		{
			return string.Empty;
		}
	}

	internal sealed class AppInfoSecureStorage : ISecureStorage
	{
		readonly Lazy<SecureStorageImplementation> _implementation;

		internal AppInfoSecureStorage(
			string packageName,
			ISecureStorage? previous
			)
		{
			_implementation = new(
				() =>
				{
					var implementation = new SecureStorageImplementation(
						packageName
						);
					return implementation;
				},
				LazyThreadSafetyMode.ExecutionAndPublication);

		}

		internal bool IsValueCreated => _implementation.IsValueCreated;

		SecureStorageImplementation Implementation
		{
			get
			{
				return _implementation.Value;
			}
		}

		internal string Alias => Implementation.Alias;

		public Task<string?> GetAsync(string key) =>
			Implementation.GetAsync(key);

		public Task SetAsync(string key, string value) =>
			Implementation.SetAsync(key, value);

		public bool Remove(string key) =>
			Implementation.Remove(key);

		public void RemoveAll() =>
			Implementation.RemoveAll();

	}
}
