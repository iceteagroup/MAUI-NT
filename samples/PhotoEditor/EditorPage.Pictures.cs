// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.ComponentModel;
using TinyClips.Core.Editing;
using TinyClips.Photo;

namespace PhotoEditor;

// Pictures in and out: opening, placing, replacing, pasting, the check before sharing, and what would be lost.
sealed partial class EditorPage
{
	/// <summary>What a picked picture is for.</summary>
	enum Purpose { Open, Place, Backdrop }

	Purpose _purpose;
	bool _keepMarks;

	/// <summary>Whether there are changes that are in no file yet.</summary>
	internal bool Unsaved => Scene != _kept;

	/// <summary>Whether the photo has anything that another photo could get.</summary>
	bool HasEdits => !Scene.Layers.IsEmpty || Scene.Crop is not null || Scene.Style.Canvas.Backdrop != LookBackdrop.None;

	// ── In ────────────────────────────────────────────────────────────────

	/// <summary>Asks where the picture comes from, when there is more than one place.</summary>
	void Pick(Purpose purpose)
	{
		Flush();
		(_purpose, _keepMarks) = (purpose, false);
		if (purpose != Purpose.Open && Files.Sources.Count() == 1) Run(() => Use(PictureSource.Files, purpose));
		else if (_side == Side.Open) Open(Side.None);
		else Open(Side.Open);
	}

	void OpenFields()
	{
		var purpose = _purpose;
		foreach (var source in Files.Sources)
		{
			var name = source switch { PictureSource.Camera => "Take a photo", PictureSource.Clipboard => "Paste", _ => source.ToString() };
			_fields.Add(Row(source.ToString(), name, false, () => Run(() => Use(source, purpose))));
		}
		if (purpose != Purpose.Open || !HasEdits) return;
		Switch("Keep the marks and the background", _keepMarks, v => _keepMarks = v);
		_fields.Add(Note("The new photo takes the place of this one, under everything you added."));
	}

	async Task Use(PictureSource source, Purpose purpose)
	{
		var keep = purpose == Purpose.Open && _keepMarks && HasEdits;
		var budget = purpose switch
		{
			Purpose.Place => Scene.RemainingPixels,
			Purpose.Backdrop => (Scene with { Backdrop = null }).RemainingPixels,
			_ => keep ? Scene.RemainingPixels + (long)Scene.Source.Width * Scene.Source.Height : PhotoAsset.MaximumPixels,
		};
		if (await Files.OpenAsync(source, budget) is not { } asset) return;
		switch (purpose)
		{
			case Purpose.Place:
				_side = Side.None;
				var image = Layer.Create(PhotoTools.Template(Scene, EditTool.Image) with { Bounds = ScreenshotImageGeometry.Place(asset.Width, asset.Height, Scene.Image) }, asset);
				Commit(Scene.Put(image), EditTool.Select, image.Id);
				break;
			case Purpose.Backdrop:
				_side = Side.Background;
				UseBackground(e => e.Use(asset));
				break;
			default:
				if (keep) Replace(asset);
				else if (await Leave()) Load(PhotoScene.Open(asset));
				break;
		}
	}

	/// <summary>Another photo under the same marks, which move and scale with it.</summary>
	internal void Replace(PhotoAsset asset)
	{
		Flush();
		var scene = Scene;
		var proposal = scene.Propose(asset, ReplacementPlacement.FitAndCenter);
		if (proposal.IsCropEmpty)
		{
			// Nothing of the crop is in the new photo.
			scene = scene with { Crop = null };
			proposal = scene.Propose(asset, ReplacementPlacement.FitAndCenter);
		}
		for (var i = 0; i < proposal.Marks.Length; i++)
			if (ScreenshotReplacement.Overflow(proposal.Marks[i], proposal.Frame) == MarkOverflow.Outside) proposal = proposal.BringIntoFrame(i);
		_templates.Clear();
		_side = Side.None;
		Commit(scene.Replace(asset, proposal), EditTool.Select);
	}

	// ── What would be lost ────────────────────────────────────────────────

	/// <summary>True when nothing would be lost, or the user doesn't mind.</summary>
	async Task<bool> Leave()
	{
		Flush();
		return !Unsaved || await DisplayAlertAsync("Discard your changes?", "This picture has changes that you have not saved.", "Discard", "Keep editing");
	}

	/// <summary>The window is asked to close. A page in a browser can only say that it has changes: the browser asks.</summary>
	internal void OnClosing(object? sender, CancelEventArgs e)
	{
		if (_leaving || !Unsaved) return;
		e.Cancel = true;
		if (!OperatingSystem.IsBrowser()) Run(Close);
	}

	/// <summary>Android's Back: out of the panel, the crop or the tool first, and then out of the application.</summary>
	protected override bool OnBackButtonPressed()
	{
		if (_side != Side.None || Canvas.Tool != EditTool.Select)
		{
			_side = Side.None;
			Present(EditTool.Select);
			return true;
		}
		if (!Unsaved) return base.OnBackButtonPressed();
		Run(Close);
		return true;
	}

	async Task Close()
	{
		if (!await Leave()) return;
		_leaving = true;
		if (OperatingSystem.IsAndroid()) Application.Current!.Quit();
		else Application.Current!.CloseWindow(Window);
	}

	// ── Out ───────────────────────────────────────────────────────────────

	/// <summary>
	/// The scene to hand out, or null while it needs a look first: after the photo was replaced, a mask may no longer cover what it did.
	/// </summary>
	PhotoScene? Output()
	{
		Flush();
		if (!_session.NeedsReview) return _session.ForOutput(_session.Revision);
		_side = Side.Export;
		Present(EditTool.Select);
		Canvas.Fit();
		return null;
	}

	void ReviewFields()
	{
		var revision = _session.Revision;
		_fields.Add(Note("You replaced the photo under your marks. Look at the picture as it is now: does everything that should be hidden still have its cover, and does no magnifier show it?"));
		var approve = Ui.Button("It is fine to share", () =>
		{
			Flush();
			if (revision == _session.Revision) _session.Approve(revision);
			Refresh();
		}, selected: true);
		approve.HeightRequest = 46;
		approve.Margin = new Thickness(0, 10, 0, 0);
		_fields.Add(approve);
	}

	static Task<byte[]> Encode(PhotoScene scene, PhotoOutput output) =>
		OperatingSystem.IsBrowser() ? Task.FromResult(PhotoRenderer.Encode(scene, output)) : Task.Run(() => PhotoRenderer.Encode(scene, output));

	async Task Copy()
	{
		if (Output() is { } scene) Files.Copy(await Encode(scene, new()));
	}

	async Task Export()
	{
		if (Output() is not { } scene) return;
		var output = _output;
		if (output.Format == PhotoFormat.Jpeg && scene.Style.Canvas.Backdrop == LookBackdrop.None) output = output with { Matte = InkColor.White };
		if (await Files.SaveAsync(await Encode(scene, output), output)) _kept = scene;
	}

	// ── Named styles ──────────────────────────────────────────────────────

	const string LooksKey = "looks";

	internal static List<ScreenshotLook> Looks
	{
		get => PhotoLooks.Read(Preferences.Default.Get(LooksKey, "[]"));
		set => Preferences.Default.Set(LooksKey, PhotoLooks.Write(value));
	}

	void LookFields()
	{
		var looks = Looks;
		Heading("My styles");
		var row = Ui.Wrap();
		void Add(string text, Action action, string? id = null)
		{
			var button = Ui.Button(text, action, id: id);
			button.Margin = new Thickness(0, 0, 8, 8);
			row.Add(button);
		}
		foreach (var look in looks) Add(look.Name, () => Use(look), "Style " + look.Name);
		Add("Save this one…", () => Run(async () =>
		{
			var name = (await DisplayPromptAsync("Save this style", "The background and the look of your marks, for other pictures.", "Save", "Cancel", "Name", 40))?.Trim();
			if (!string.IsNullOrEmpty(name)) Save(name);
		}), "Save this style");
		if (looks.Count > 0)
			Add("Remove…", () => Run(async () =>
			{
				var name = await DisplayActionSheetAsync("Remove a style", "Cancel", null!, [.. looks.Select(l => l.Name)]);
				if (!looks.Exists(l => l.Name == name)) return;
				Looks = [.. looks.Where(l => l.Name != name)];
				Refresh();
			}), "Remove a style");
		_fields.Add(row);
	}

	/// <summary>Keeps the style of the picture under this name, in place of an older one of the same name.</summary>
	internal void Save(string name)
	{
		Flush();
		var look = new ScreenshotLook(Guid.NewGuid(), name, PhotoLooks.Of(Scene, _templates.Values));
		Looks = [.. Looks.Where(l => l.Name != name), look];
		Refresh();
	}

	void Use(ScreenshotLook look)
	{
		Flush();
		var selected = Selected?.Id;
		_templates.Clear();
		Commit(Scene.ApplyStyle(look.Style, restyle: true), EditTool.Select, selected);
	}
}
