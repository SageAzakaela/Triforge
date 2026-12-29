using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Interactivity;
using Triforge.Editor.Controls;
using Triforge.Editor.Engine;
using Triforge.Editor.Views;
using Triforge.Modding;

namespace Triforge.Editor;

internal static partial class SelfTest
{
    // --tilesheets copies assets into the supplied test folder and creates an empty project.
    private static void TilesheetTest(MainWindow w, string folder, string assets, Action<string> log)
    {
        int checks = 0;
        void Check(bool ok, string text)
        {
            log((ok ? "PASS " : "FAIL ") + text);
            if (!ok) throw new Exception(text);
            checks++;
        }
        void Settle() => Pump(Task.Delay(120));
        void Click(Button button) { button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Settle(); }
        void Drag(PixelGrid grid, int x, int y, int u, int v)
        {
            grid.TestButton(MouseButton.Left, new(x,y)); grid.TestMove(new(u,v)); grid.TestUp(new(u,v)); Settle();
        }
        TilesheetWindow Picker()
        {
            Click(w.StampMode);
            Check(w.StampTilesheetsButton?.IsEnabled == true, "Stamp exposes the tilesheet button with the mouse");
            Click(w.StampTilesheetsButton);
            Check(w.TilesheetDialog != null, "Tilesheet button opens visual picker");
            return w.TilesheetDialog;
        }
        void Use(TilesheetWindow d)
        {
            Click(d.UseButton); Pump(d.Pending); Pump(w.TilesheetPending); Settle();
            Check(w.TilesheetDialog == null, "Use selection closes picker and returns to map");
        }
        void Import(TilesheetWindow d, string path)
        {
            d.ImportPath = path; Click(d.ImportButton); Pump(d.Pending); Settle();
        }
        string pics = Path.Combine(folder, "owned-images"); Directory.CreateDirectory(pics);
        var colors = new[] {0xff3535e0u,0xff35d535u,0xffe05535u,0xff35d5e0u,0u,0xffd535d5u};
        var pixels = new uint[48*32];
        for (int y=0;y<32;y++) for(int x=0;x<48;x++) pixels[y*48+x]=colors[y/16*3+x/16];
        string a = Path.Combine(pics,"Garden.png"); Png.Write(a,pixels,48,32);
        string bad = Path.Combine(pics,"bad-size.png"); Png.Write(bad,new uint[17*16],17,16);
        string corrupt = Path.Combine(pics,"broken.png"); File.WriteAllText(corrupt,"not a PNG");
        Pump(w.Open(FindNode(w,MapKind.Field,1))); w.SetLayer(EditLayer.Lower); Settle();
        var original = (int[,])w.OpenTiles.Clone();
        var d = Picker();
        Check(!d.UseButton.IsEnabled, "Empty library requires an image and selection");
        int journal = w.JournalCount;
        Import(d,bad);
        Check(w.JournalCount==journal && (w.World.Tilesets?.Count??0)==0 && d.Message.Contains("multiples"), "Invalid dimensions show actionable error without changing project");
        Import(d,corrupt);
        Check(w.JournalCount==journal && d.Message.Contains("PNG"), "Corrupt image is rejected without a journal step");
        Import(d,a);
        int first = d.SelectedId;
        Check(first>0 && w.World.Map(1).Tileset==0 && w.World.Tilesets.Single().Types.Length==6, "Import adds a reusable sheet without altering the map");
        Check(d.SheetGrid.Bitmap.PixelSize==new PixelSize(48,32), "Picker retains three columns and two rows from original image");
        File.Delete(a);
        Check(File.Exists(w.TilesetFile(w.World.Tilesets.Single())), "Imported copy survives removal of original image");
        Click(d.ZoomIn);
        Check(d.SheetGrid.Zoom==3, "Mouse zoom magnifies the sheet");
        // Real Avalonia pointer events at the zoomed tile's center.
        var point = d.SheetGrid.TranslatePoint(d.SheetGrid.PointOf(new PixelPoint(2,1)),d)!.Value;
        d.MouseDown(point,MouseButton.Left); d.MouseUp(point,MouseButton.Left); Settle();
        Check(d.SheetGrid.Chosen==new PixelRect(2,1,1,1) && d.UseButton.IsEnabled, "Actual pointer click selects a single tile at zoom");
        Snap(d,Path.Combine(folder,"tilesheet-single.png"));
        Use(d);
        Check(w.Brush[0,0]==BookMap.OwnBase+5 && w.World.Map(1).Tileset==first, "Use maps the chosen tile to the active field");
        Drag(w.MapGrid,3,3,3,3);
        Check(w.OpenTiles[3,3]==BookMap.OwnBase+5 && w.OpenPicture.TilePictures[BookMap.OwnBase+5][0]==colors[5], "Chosen artwork is painted and rendered on map");
        Pump(w.UndoStep(true)); Check(w.OpenTiles[3,3]==original[3,3],"Undo removes placed tile");
        Pump(w.UndoStep(false)); Check(w.OpenTiles[3,3]==BookMap.OwnBase+5,"Redo restores placed tile");

        d=Picker();
        Drag(d.SheetGrid,1,1,1,1);
        Check(!d.UseButton.IsEnabled,"Transparent-only selection cannot create an invisible stamp");
        Drag(d.SheetGrid,2,1,1,0);
        Check(d.SheetGrid.Chosen==new PixelRect(1,0,2,2), "Reverse drag selects original rectangular group across source rows");
        Snap(d,Path.Combine(folder,"tilesheet-group.png"));
        d.Width=640; d.Height=440; Settle(); Snap(d,Path.Combine(folder,"tilesheet-compact.png"));
        var usePoint=d.UseButton.TranslatePoint(new Point(0,0),d)!.Value;
        Check(usePoint.Y>=0 && usePoint.Y+d.UseButton.Bounds.Height<=d.ClientSize.Height,"Use selection remains visible at the minimum window size");
        d.Width=940; d.Height=700; Settle();
        Use(d);
        var expected=new[,]{{BookMap.OwnBase+1,BookMap.OwnBase+2},{-1,BookMap.OwnBase+5}};
        Check(w.Brush.Cast<int>().SequenceEqual(expected.Cast<int>()), "Group preserves original row stride and transparent hole");
        int beforeStroke=w.JournalCount;
        Drag(w.MapGrid,7,7,11,7);
        Check(w.OpenTiles[7,11]==expected[0,0] && w.OpenTiles[8,12]==expected[1,1] && w.OpenTiles[8,7]==original[8,7], "Drag stamps groups and leaves transparent cells unchanged");
        Check(w.JournalCount==beforeStroke+1,"Entire drag is a single undo step");
        Pump(w.UndoStep(true)); Check(w.OpenTiles[7,11]==original[7,11],"Undo whole group stroke");
        Pump(w.UndoStep(false));
        Drag(w.MapGrid,29,29,29,29);
        Check(w.OpenTiles[29,29]==expected[0,0],"Group placement clips safely at map edge");
        w.SetLayer(EditLayer.Upper); Settle();
        d=Picker(); Drag(d.SheetGrid,1,0,2,1); Use(d);
        var lower=(int[,])w.OpenTiles.Clone();
        Drag(w.MapGrid,5,5,5,5);
        Check(w.OpenUpper[5,5]==expected[0,0] && w.OpenUpper[6,5]==-1 && lower.Cast<int>().SequenceEqual(w.OpenTiles.Cast<int>()),"Upper layer places group without changing lower layer");
        Pump(w.UndoStep(true)); Check(w.OpenUpper[5,5]==-1,"Undo upper stamp"); Pump(w.UndoStep(false));

        // Import a second image; an identical pixel tile with a different type must get its own ID.
        string b=Path.Combine(pics,"Water and stone.png");
        var next=new uint[32*16];
        for(int y=0;y<16;y++)for(int x=0;x<32;x++)next[y*32+x]=x<16?colors[1]:0xff709ab8u;
        Png.Write(b,next,32,16);
        d=Picker(); Import(d,b); int second=d.SelectedId;
        w.SetTilesetType(second,0,8);
        Drag(d.SheetGrid,0,0,1,0); Use(d);
        int combined=w.World.Map(1).Tileset;
        Check(combined!=first && combined!=second,"Combining sheets preserves independent imported originals");
        Check(w.Brush[0,0]==BookMap.OwnBase+6 && w.Brush[0,1]==BookMap.OwnBase+7,"Additional sheet appends tiles without remapping existing IDs");
        Check(w.World.Tilesets.First(s=>s.Id==combined).Types[6]==8,"Combining preserves tile collision type, including visually identical tiles");
        Check(w.OpenPicture.TilePictures[BookMap.OwnBase+5][0]==colors[5] && w.OpenUpper[5,5]==expected[0,0],"Previously placed artwork survives sheet combination");
        Drag(w.MapGrid,14,12,14,12);
        Check(w.OpenUpper[12,14]==BookMap.OwnBase+6 && w.OpenUpper[12,15]==BookMap.OwnBase+7,"Second image places on map upper layer");
        Check(w.Save(),"Save disposable project with imported and combined sheets");
        Pump(w.UndoStep(true)); Pump(w.UndoStep(true));
        Check(w.World.Map(1).Tileset==first && w.Brush.Cast<int>().All(i=>i<BookMap.OwnBase),"Undo sheet combination restores attachment and clears stale custom brush");
        Check(w.Save(),"Save while combination is undone");
        Pump(w.UndoStep(false)); Pump(w.UndoStep(false));
        Check(w.OpenUpper[12,14]==BookMap.OwnBase+6 && w.OpenPicture.TilePictures[BookMap.OwnBase+7][0]==0xff709ab8u,"Redo after save restores immutable combined artwork and placement");
        d=Picker(); d.Sheets.SelectedIndex=w.StampSheets().FindIndex(s=>s.Id==second); Settle();
        Drag(d.SheetGrid,0,0,1,0); int beforeReuse=w.JournalCount; Use(d);
        Check(w.World.Tilesets.First(s=>s.Id==combined).Types.Length==8 && w.JournalCount==beforeReuse,"Repeated selection reuses existing tiles without adding undo noise");

        // Cancel neither places art nor attaches another sheet.
        d=Picker(); int cancelAt=w.JournalCount; d.Close(); Pump(w.TilesheetPending);
        Check(w.JournalCount==cancelAt,"Closing picker without using selection changes nothing");
        Check(w.Save(),"Save final fixture");
        var savedLower=(int[,])w.OpenTiles.Clone(); var savedUpper=(int[,])w.OpenUpper.Clone();
        Snap(w,Path.Combine(folder,"tilesheet-map.png"));
        var again=new MainWindow(new GameDataChoice("Tilesheet test","",assets)){Width=1400,Height=860};
        again.Show(); Pump(again.Ready); Pump(again.Open(FindNode(again,MapKind.Field,1))); Settle();
        Check(savedLower.Cast<int>().SequenceEqual(again.OpenTiles.Cast<int>()) && savedUpper.Cast<int>().SequenceEqual(again.OpenUpper.Cast<int>()),"Reopening restores both placed layers");
        Check(again.StampSheets().Count==3 && again.ReadStampSheet(again.StampSheets().First(s=>s.Id==first)).Columns==3,"Reopening restores original sheet layout and library");
        Check(again.OpenPicture.TilePictures[BookMap.OwnBase+7][0]==0xff709ab8u,"Reopening reconstructs combined artwork");
        again.Close();

        // Generated sheets may be shared by fields: adding art must fork the edited field, preserving the other.
        int shared=w.MakeField("Shared art",0,30,30,44,tileset:combined);
        Pump(w.Open(FindNode(w,MapKind.Field,shared))); Settle();
        Check(w.Brush.Cast<int>().All(t=>t<BookMap.OwnBase),"Opening another map clears custom brush instead of reinterpreting its IDs");
        Pump(w.UseStampTilesheet(second,new PixelRect(0,0,2,1))); Drag(w.MapGrid,2,2,2,2);
        var otherTiles=(int[,])w.OpenTiles.Clone();
        Pump(w.Open(FindNode(w,MapKind.Field,1))); w.SetLayer(EditLayer.Lower); Settle();
        string c=Path.Combine(pics,"New ornament.png"); Png.Write(c,Enumerable.Repeat(0xffaaee66u,256).ToArray(),16,16);
        d=Picker(); Import(d,c); int third=d.SelectedId; Drag(d.SheetGrid,0,0,0,0); Use(d);
        int fork=w.World.Map(1).Tileset;
        Check(fork!=combined && w.World.Map(shared).Tileset==combined,"Adding to a shared generated sheet forks only the edited field");
        Check(w.World.Tilesets.First(s=>s.Id==combined).Types.Length==8,"Shared source sheet stays unchanged");
        Pump(w.Open(FindNode(w,MapKind.Field,shared))); Settle();
        Check(otherTiles.Cast<int>().SequenceEqual(w.OpenTiles.Cast<int>()) && w.OpenPicture.TilePictures[BookMap.OwnBase+7][0]==0xff709ab8u,"Other map retains its painted tiles and artwork");

        // An existing recipe-based terrain tile must survive combining custom art, including undo and disk reload.
        int terrainSet=w.World.Tilesets.Max(s=>s.Id)+1;
        w.World.Tilesets.Add(new BookTileset {Id=terrainSet,Name="Local terrain",Types=new[]{0},Surfaces=new(){new SurfaceRecipe(44,2,3,511,0)}});
        int terrainMap=w.MakeField("Terrain with art",0,30,30,44,tileset:terrainSet);
        Pump(w.Open(FindNode(w,MapKind.Field,terrainMap))); Settle();
        uint[] terrainPixels=w.OpenPicture.TilePictures[BookMap.OwnBase].ToArray();
        w.TestSetBrush(new[,]{{BookMap.OwnBase}}); Drag(w.MapGrid,1,1,1,1);
        d=Picker(); d.Sheets.SelectedIndex=w.StampSheets().FindIndex(s=>s.Id==third); Settle(); Drag(d.SheetGrid,0,0,0,0); Use(d);
        Check(w.OpenPicture.TilePictures[BookMap.OwnBase].SequenceEqual(terrainPixels) && w.OpenTiles[1,1]==BookMap.OwnBase,"Generated terrain pixels and map IDs survive custom image addition");
        Pump(w.UndoStep(true)); Check(w.World.Map(terrainMap).Tileset==terrainSet && w.World.Tilesets.First(s=>s.Id==terrainSet).Surfaces!=null,"Undo restores recipe-based terrain attachment");
        Pump(w.UndoStep(false));
        Pump(w.UseStampTilesheet(third,new PixelRect(0,0,1,1))); Drag(w.MapGrid,4,4,4,4);
        Check(w.Save(),"Save terrain and custom art together");
        again=new MainWindow(new GameDataChoice("Terrain test","",assets)){Width=1400,Height=860};
        again.Show(); Pump(again.Ready); Pump(again.Open(FindNode(again,MapKind.Field,terrainMap))); Settle();
        Check(again.OpenPicture.TilePictures[BookMap.OwnBase].SequenceEqual(terrainPixels) && again.OpenPicture.TilePictures[again.OpenTiles[4,4]][0]==0xffaaee66u,"Reopening reconstructs both generated terrain and owned artwork");
        again.Close();
        // A combined sheet has padding once its tile count exceeds one row.
        string many=Path.Combine(pics,"Many tiles.png");
        var manyPixels=new uint[33*16*16];
        for(int y=0;y<16;y++)for(int x=0;x<33*16;x++)manyPixels[y*33*16+x]=0xff000000u+(uint)(x/16+1)*0x00030102u;
        Png.Write(many,manyPixels,33*16,16);
        d=Picker(); Import(d,many); Drag(d.SheetGrid,0,0,32,0); Use(d);
        int padded=w.World.Map(terrainMap).Tileset;
        d=Picker(); d.Sheets.SelectedIndex=w.StampSheets().FindIndex(s=>s.Id==padded); Settle();
        Drag(d.SheetGrid,31,1,31,1);
        Check(!d.UseButton.IsEnabled,"Padding cells in a generated sheet cannot be selected as art");
        d.Close(); Pump(w.TilesheetPending);
        // Missing files must not allocate new map art or leave a usable stale selection.
        string missing=w.TilesetFile(w.World.Tilesets.First(s=>s.Id==third)); File.Move(missing,missing+".held");
        try
        {
            d=Picker(); d.Sheets.SelectedIndex=w.StampSheets().FindIndex(s=>s.Id==third); Settle();
            Check(!d.UseButton.IsEnabled && d.Message.Contains("missing"),"Missing image disables selection and explains how to restore it");
            d.Close(); Pump(w.TilesheetPending);
        }
        finally {File.Move(missing+".held",missing);}
        Pump(w.Open(new MapNode {Kind=MapKind.Area,Id=44,Name="Original game area"})); Settle();
        Check(w.StampTilesheetsButton?.IsEnabled==false,"Original game maps clearly disable unsupported custom image placement");
        log($"tilesheets: {checks} passed");
    }
}
