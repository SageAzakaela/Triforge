using Avalonia.Platform.Storage;
using Triforge.Editor.Engine;

namespace Triforge.Editor.Views;

public sealed partial class DatabaseWindow
{
    internal string TestAsepriteImportPath, TestTiledTilesetPath;

    private async Task<string> AssetImportPath(string testPath, string title, params string[] extensions)
    {
        if (testPath != null) return testPath;
        var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = title, AllowMultiple = false,
            FileTypeFilter = new[] { new FilePickerFileType(title) { Patterns = extensions.Select(e => "*." + e).ToArray() } },
        });
        return files.FirstOrDefault()?.TryGetLocalPath();
    }

    internal async Task<string> ImportAseprite()
    {
        if (_anOwner == null) return "Choose a sprite or effect first.";
        string path = await AssetImportPath(TestAsepriteImportPath, "Import Aseprite animation", "aseprite", "ase");
        if (path == null) return null;
        try
        {
            // Freeze the selected owner and look while reading. No object is edited until the preview is accepted.
            object owner = _anOwner;
            var previous = Look;
            string previousKey = previous?.Key(), ownerName = OwnerName;
            var plan = await Task.Run(() => ExternalAssetImport.ReadAnimation(path));
            var result = ExternalAssetImport.Append(previous, plan);
            string action = previous == null
                ? $"Create a custom look for {ownerName}; '{result.Otherwise}' is its default animation."
                : $"Append to {ownerName}. Existing pictures, animation mappings and origin stay unchanged. Duplicate tag names get a numbered suffix. Assign new animations in Shows when ready.";
            var preview = new ExternalImportPreview("Import Aseprite · " + plan.Name, plan.Summary + " " + action,
                plan.Look.Pictures[0], plan.Look.FrameWidth, plan.Look.FrameHeight, plan.Notes, plan.Look);
            if (!await preview.Confirm(this)) return "Aseprite import cancelled. No pictures or animations changed.";
            if (_anOwner != owner || Look != previous || Look?.Key() != previousKey) throw new InvalidOperationException("The selected look changed. Import again for the current selection.");
            Checkpoint(); AnRemember();
            Look = result; _anPicture = previous?.Pictures.Count ?? 0; _anAnim = previous?.Animations.Count ?? 0; _anStep = 0;
            AnMark(); AnBuild(); Checkpoint();
            return $"Imported {plan.Look.Pictures.Count} pictures and {plan.Look.Animations.Count} animations. Undo or Cancel takes it back; Save keeps the pictures in the project.";
        }
        catch (Exception ex)
        {
            string message = "Aseprite import could not complete: " + ex.Message;
            if (!MainWindow.SelfTesting) await Dialogs.Ask(this, "Import Aseprite", message, "OK");
            return message;
        }
    }

    internal async Task<string> ImportTiledTileset()
    {
        if (!_tilesetsOn || _newTileset == null) return "Open a project to import a custom tileset.";
        string path = await AssetImportPath(TestTiledTilesetPath, "Import Tiled tileset", "tsx", "tsj", "json");
        if (path == null) return null;
        try
        {
            var plan = await GameEngine.Run(() => ExternalAssetImport.ReadTileset(path));
            var preview = new ExternalImportPreview("Import Tiled tileset · " + plan.Name, plan.Summary, plan.Preview, plan.PreviewWidth, plan.PreviewHeight, plan.Notes);
            if (!await preview.Confirm(this)) return "Tiled tileset import cancelled. No tilesets changed.";
            byte[] png = ExternalImportPreview.PngBytes(plan);
            string staged = Path.Combine(Path.GetTempPath(), "triforge_tileset_" + Guid.NewGuid().ToString("N") + ".png");
            File.WriteAllBytes(staged, png);
            Checkpoint();
            int id = _newTileset(staged, plan.Name);
            if (id < 0) { File.Delete(staged); throw new InvalidDataException("The tileset picture could not be added."); }
            var sets = _tilesets();
            var added = sets.Single(t => t.Id == id);
            Array.Copy(plan.Types, added.Types, plan.Types.Length);
            _tilesetAt = sets.FindIndex(t => t.Id == id);
            ShowTilesets(); Checkpoint();
            return "Imported " + plan.Name + ". Undo or Cancel takes it back; Save keeps the picture in the project.";
        }
        catch (Exception ex)
        {
            string message = "Tiled tileset import could not complete: " + ex.Message;
            if (!MainWindow.SelfTesting) await Dialogs.Ask(this, "Import Tiled tileset", message, "OK");
            return message;
        }
    }
}
