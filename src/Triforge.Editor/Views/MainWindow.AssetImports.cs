using Avalonia.Platform.Storage;
using Triforge.Editor.Engine;
using Triforge.Modding;

namespace Triforge.Editor.Views;

public sealed partial class MainWindow
{
    internal string TestTiledImportPath;
    internal Action TestTiledBeforeCommit;

    private async Task ImportTiledMap()
    {
        string result = await ImportTiledMapFile();
        if (result != null) _state.Text = result;
    }

    internal async Task<string> ImportTiledMapFile()
    {
        if (_worldBroken) return "Repair or reopen the project before importing a map.";
        string path = TestTiledImportPath;
        if (path == null)
        {
            var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = "Import Tiled map", AllowMultiple = false,
                FileTypeFilter = new[] { new FilePickerFileType("Tiled maps") { Patterns = new[] { "*.tmx", "*.tmj", "*.json" } } },
            });
            path = files.FirstOrDefault()?.TryGetLocalPath();
        }
        if (path == null) return null;
        try
        {
            var solid = _project.UpperSolid?.ToArray() ?? Array.Empty<int>();
            var plan = await GameEngine.Run(() => ExternalAssetImport.ReadMap(path, solid));
            var preview = new ExternalImportPreview("Import Tiled map · " + plan.Name, plan.Summary, plan.Preview, plan.PreviewWidth, plan.PreviewHeight, plan.Notes);
            if (!await preview.Confirm(this)) return "Tiled import cancelled. No project data changed.";
            if (!(solid.Order().SequenceEqual((_project.UpperSolid ?? new()).Order())))
                throw new InvalidOperationException("Upper-layer blocking changed during the preview. Import again to use the current settings.");
            var shared = new SharedMap
            {
                Kind = "map", Name = plan.Name, Map = plan.Map,
                Tileset = new BookTileset { Name = plan.Name + " tiles", Types = plan.Types },
                TilesetPicture = Convert.ToBase64String(ExternalImportPreview.PngBytes(plan)),
            };
            // Keep the existing importer inside one outer transaction. Even a staging/refresh failure
            // must restore the project and remove any unfinished inner journal session.
            var step = Begin(plan.Name + " imported from Tiled", new[] { "world", "book" }, MapNode.None);
            int active = _sessions.Count;
            try
            {
                string result = await Import(shared, ImportTo.New);
                if (SelfTesting) TestTiledBeforeCommit?.Invoke();
                End(step);
                return result;
            }
            catch
            {
                foreach (var pending in _sessions.Skip(active).ToArray()) Discard(pending);
                await Revert(step);
                await Refresh(step, true);
                throw;
            }
        }
        catch (Exception ex)
        {
            string message = "Tiled import could not complete: " + ex.Message;
            await Tell("Import Tiled map", message);
            return message;
        }
    }
}
