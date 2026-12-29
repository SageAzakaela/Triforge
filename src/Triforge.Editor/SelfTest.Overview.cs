using Triforge.Modding;
using Triforge.Api;
using Avalonia.Controls;
using Avalonia.VisualTree;
using Avalonia.Interactivity;
using Triforge.Editor.Views;

namespace Triforge.Editor;

internal static partial class SelfTest
{
    private static void OverviewTest(MainWindow w,string folder,string assets,Action<string> log)
    {
        void Check(bool ok,string message){log((ok?"PASS ":"FAIL ")+message);if(!ok)throw new Exception(message);}
        void Pause()=>Pump(Task.Delay(120));
        void Click(Button b)=>b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        if(Environment.GetCommandLineArgs().Contains("--destinations"))
        {
            var book=w.BookModel;
            var e=new ScriptEvent{Id=book.NewEventId(),Name="Test gate",Map=EventBook.FieldKey(w.OpenNode.Id),X=8,Y=9};
            e.Pages.Add(new EventPage{Commands={new(){Op="transfer",N=[3,w.OpenNode.Id,4,5,2,1]}}});
            book.Events.Add(e);
            string original=book.ToJson();
            Click(w.OverviewTab);Pause();
            var panelTest=w._overview;Pump(panelTest.Pending);Pause();
            var v=panelTest.View;
            var m=v.Selected;
            var target=m.Destinations.Single(t=>t.Label.Contains("Test gate"));
            var point=new Avalonia.Point((m.Box.X+target.At.X)*v.Scale+v.Offset.X,(m.Box.Y+target.At.Y)*v.Scale+v.Offset.Y);
            Check(!v.PickEntrance(m,point),"Hidden entrance layer ignores clicks");
            panelTest.GetVisualDescendants().OfType<CheckBox>().Single(c=>c.Content as string=="Entrances").IsChecked=true;
            Check(v.PickEntrance(m,point) && v.Mark==target.At,"Pick a project transfer at the zoomed marker");
            Pause();Snap(w,Path.Combine(folder,"destination.png"));
            bool shown=false;
            w.TestCommandWindow=dialog=>{shown=true;dialog.Show();Pause();dialog.TestCancel();};
            var action=panelTest.GetVisualDescendants().OfType<Button>().First(b=>b.Content as string=="Change destination");
            Click(action);Pump(panelTest.Pending);Pause();
            w.TestCommandWindow=null;
            Check(shown && book.ToJson()==original && w._overview==null,"Cancel leaves scripted route and source unchanged");
            Click(w.OverviewTab);Pause();
            var edit=w._overview;Pump(edit.Pending);Pause();
            w.TestCommandWindow=dialog=>{
                dialog.Show();Pause();
                dialog.GetVisualDescendants().OfType<NumericUpDown>().First(n=>n.Value==4).Value=6;
                dialog.TestOk();
            };
            Click(edit.GetVisualDescendants().OfType<Button>().First(b=>b.Content as string=="Change destination"));
            Pump(edit.Pending);Pause();
            w.TestCommandWindow=null;
            Check(e.Pages.Last().Commands.Single().Arg(2)==6,"Change only the selected arrival");
            Pump(w.UndoStep(true));Pause();
            Check(w.BookModel.ToJson()==original,"Undo restores the project route");
            w.BookModel.Events.RemoveAll(item=>item.Id==e.Id);
        }
        var before=w.TestWorldJson();var events=w.BookModel.ToJson();var decor=w.DecorModel.ToJson();
        Click(w.OverviewTab);Pause();
        var panel=w._overview;Pump(panel.Pending);Pause();
        var view=panel.View;
        Check(view.Selected.Image!=null,"Read unsaved field artwork");
        double fit=view.Scale;view.Zoom(2);
        Check(view.Scale>fit,"Zoom in");view.Fit();Check(view.Scale==fit,"Fit World");
        Snap(w,Path.Combine(folder,"overview.png"));
        if(panel.Picker.ItemCount>1)
        {
            panel.Picker.SelectedIndex=1;Pause();panel.Picker.SelectedIndex=0;Pump(panel.Pending);
            Check(view.World!=null && view.Selected.Image!=null,"World switch during rendering");
        }
        view.Activate(view.Selected);Pause();
        Check(w._overview==null,"Return to the open map");
        var a=new MainWindow.Sheet(1,"A",0,0,32,32);var b=new MainWindow.Sheet(2,"B",32,0,64,32);
        a.Links.Add(2);
        MainWindow.ValidateLinks(new("Test",[a,b]));
        Check(a.Warnings.Count==1 && b.Warnings.Count==0,"Detect a one-way transfer");
        var launch=w.OpenContinent();Pause();var d=w.WorldDialog;
        d.Across.SelectedIndex=d.Down.SelectedIndex=0;d.Extent.SelectedIndex=0;
        Check(d.Pair.IsChecked!=true && d.Night==null,"Default world has no paired maps");
        d.Seed.Value=42173;Pause();
        if(Environment.GetCommandLineArgs().Contains("--stress-world"))
        {
            void VerifyFrame(bool night)
            {
                var clock=System.Diagnostics.Stopwatch.StartNew();
                while((!d.Generate.IsEnabled || d.RenderedLand!=d.Shown) && clock.Elapsed.TotalSeconds<150)Pause();
                log($"{d.LiveState} after {clock.ElapsedMilliseconds} ms, peak {System.Diagnostics.Process.GetCurrentProcess().PeakWorkingSet64/1048576} MiB");
                Check(d.RenderedLand==d.Shown && d.Shown.Dark==night && d.Shown.Width>=280 && d.Shown.Height>=280 &&
                    d.TerrainImage.Source?.Size.Width<=1920,"Full-size live terrain and bounded bitmap");
                Snap(d,Path.Combine(folder,night?"max-dark.png":"max-light.png"));
            }
            d.Extent.SelectedIndex=2;d.Across.SelectedIndex=3;d.Down.SelectedIndex=3;
            VerifyFrame(false);
            d.Pair.IsChecked=true;d.ShowNight.IsChecked=true;
            VerifyFrame(true);
            d.WorldLocks["Trees"].Dial.Value=0;d.WorldLocks["Trees"].Dial.Value=175;
            VerifyFrame(true);
            Check(d.Shown.Geography.Trees==175,"Latest full-size slider value wins");
            d.ShowNight.IsChecked=false;Pause();d.Close();Pump(launch);Pause();
            Check(before==w.TestWorldJson() && events==w.BookModel.ToJson() && decor==w.DecorModel.ToJson(),"Cancel during redraw leaves no project edits");
            return;
        }
        void Page(string name)
        {
            var tab=d.GetVisualDescendants().OfType<Button>().Single(b=>b.Name=="WorldPage"+name);
            Click(tab);Pause();
            Check(tab.Classes.Contains("gold") && d.Artwork.IsEffectivelyVisible && d.Generate.IsEffectivelyVisible,
                name+" keeps preview and creation available");
        }
        if(Environment.GetCommandLineArgs().Contains("--live-world"))
        {
            void WaitArt()
            {
                for(int i=0;i<80 && (!d.Generate.IsEnabled || d.RenderedLand!=d.Shown);i++)Pause();
                log(d.LiveState);
                if(!d.Generate.IsEnabled || d.RenderedLand!=d.Shown)Snap(d,Path.Combine(folder,"failed.png"));
                Check(d.Generate.IsEnabled && d.RenderedLand==d.Shown && d.RenderedLand!=null &&
                    d.TerrainImage.Source!=null && !d.Busy,"Live terrain catches up without opening inspector");
            }
            WaitArt();Page("Terrain");
            var first=d.TerrainImage.Source;
            var sea=d.WorldLocks["Sea"].Dial;
            for(int i=0;i<80 && first==d.TerrainImage.Source;i++)
            {
                sea.Value=10+i;Pump(Task.Delay(35));
            }
            Check(first!=d.TerrainImage.Source,"Refresh artwork during continuous slider input");
            sea.Value=67;
            WaitArt();
            Check(d.RenderedLand==d.Plan && sea.Value==67,"Latest slider value wins");
            Check(first!=d.TerrainImage.Source && d.Shown.Seed==42173 && d.DraftView==null,"Slider replaces live artwork in place");
            Snap(d,Path.Combine(folder,"live-light.png"));
            d.Pair.IsChecked=true;d.ShowNight.IsChecked=true;
            Page("Scenery");
            d.WorldLocks["Trees"].Dial.Value=0;
            WaitArt();var sparse=d.TerrainImage.Source;
            d.WorldLocks["Trees"].Dial.Value=195;
            WaitArt();
            Check(d.RenderedLand.Dark && d.RenderedLand.Geography.Trees==195 && d.TerrainImage.Source!=sparse,"Dark scenery follows sliders");
            Snap(d,Path.Combine(folder,"live-dark.png"));
            d.LiveTerrain.IsChecked=false;
            Check(d.RenderedLand==null && d.TerrainImage.Source!=null,"Planning markers remain available");
            d.LiveTerrain.IsChecked=true;d.ShowNight.IsChecked=false;d.Pair.IsChecked=false;
            sea.Value=50;d.WorldLocks["Trees"].Dial.Value=100;WaitArt();
            Check(!d.RenderedLand.Dark && w.TestWorldJson()==before && w.BookModel.ToJson()==events &&
                w.DecorModel.ToJson()==decor,"Live previews preserve project, events and decoration");
        }
        Page("Terrain");Page("Height");
        Snap(d,Path.Combine(folder,"height.png"));
        Page("Scenery");Snap(d,Path.Combine(folder,"scenery.png"));
        Page("Biomes");Page("Presets");Page("Population");
        Check(d.Populate.IsEffectivelyVisible && !d.Rates[0].IsEffectivelyVisible,"Hide inactive population rates");
        d.Populate.IsChecked=true;Pause();
        Check(d.Rates[0].IsEffectivelyVisible,"Reveal rates when population is enabled");
        Snap(d,Path.Combine(folder,"population-page.png"));
        d.Populate.IsChecked=false;Page("World");
        Snap(d,Path.Combine(folder,"world-plan.png"));
        if(Environment.GetCommandLineArgs().Contains("--sketch"))
        {
            Click(d.CompareSeeds);Pause();
            Check(d.Gallery!=null && d.Candidates.Count==4,"Compare four layouts");
            Snap(d.Gallery,Path.Combine(folder,"gallery.png"));
            Click(d.Candidates[0]);Pause();
            Check(d.Gallery==null && d.Seed.Value==42173,"Choose a layout without applying it");
        }
        if(Environment.GetCommandLineArgs().Contains("--sketch"))
        {
            d.Pair.IsChecked=true;d.ShowNight.IsChecked=true;
            Click(d.Artwork);
            for(int i=0;i<400 && d.BackToPlan==null && d.Failure==null;i++)Pause();
            if(d.Failure!=null)throw d.Failure;
            Pump(d.DraftView.Pending);Click(d.DraftView.PaintWorld);Pause();
            var night=w.SketchDialog;
            Check(night?.Land.Base.Dark==true,"Open independent Dark World draft");
            night.Tool.SelectedIndex=(int)MainWindow.Ink.Land;
            night.BeginStroke(new(8,5),false);night.Drag(new(20,5));Pump(night.Pending);
            if(night.Failure!=null)throw night.Failure;
            Check(night.Frames>0,"Preview Dark World artwork during drag");
            Snap(night,Path.Combine(folder,"night-drag.png"));
            night.Finish();Pump(night.Save());
            for(int i=0;i<100 && d.Busy;i++)Pause();
            Check(d.NightGuides?.Paint.Count>0 && d.Guides==null && d.NightGuides.Paint.Keys.All(p=>!d.Night.Water.Contains(p)),"Apply only to the Dark World draft");
            d.ShowNight.IsChecked=false;d.Pair.IsChecked=false;Pause();
            Check(d.Night==null && d.Guides==null,"Disable paired generation without altering the Light World");
        }
        Click(d.Artwork);
        for(int i=0;i<400 && d.BackToPlan==null && d.Failure==null;i++)Pause();
        if(d.Failure!=null)throw d.Failure;
        Check(d.BackToPlan!=null,"Open generation preview");
        Pump(d.DraftView.Pending);Pause();
        var maps=d.DraftView.View.World.Maps;
        foreach(var m in maps)foreach(var msg in m.Warnings)log(msg);
        Check(maps.Count==4 && maps.All(m=>m.Image!=null && m.Mask!=null && m.Links.Count>0),"Stitch generated terrain, collision and routes");
        Snap(d,Path.Combine(folder,"preview.png"));
        bool sketch=Environment.GetCommandLineArgs().Contains("--sketch");
        if(sketch)
        {
            void ChangeGrid(Button button,int count)
            {
                var prior=d.DraftView;
                Click(button);
                for(int i=0;i<400 && (d.DraftView==prior || d.DraftView==null) && d.Failure==null;i++)Pause();
                if(d.Failure!=null)throw d.Failure;
                Pump(d.DraftView.Pending);
                Check(d.DraftView.View.World.Maps.Count==count && d.DraftView.View.World.Maps.All(m=>m.Image!=null),"Rebuild draft grid to "+count+" regions");
            }
            ChangeGrid(d.Wider,6);
            ChangeGrid(d.Narrower,4);
            Click(d.DraftView.PaintWorld);Pause();
            var draft=w.SketchDialog;
            Check(draft!=null,"Open brush from generator preview");
            draft.Tool.SelectedIndex=(int)MainWindow.Ink.Forest;
            draft.BeginStroke(new(29,20),false);draft.Drag(new(35,20));Pump(draft.Pending);
            Check(draft.Frames>0 && !draft.Apply.IsEnabled,"Render forest during generator drag");
            draft.Finish();
            Pump(draft.Pending);if(draft.Failure!=null)throw draft.Failure;
            Snap(draft,Path.Combine(folder,"design.png"));
            Pump(draft.Save());Pause();
            Check(d.Guides?.Paint.Count>0 && d.Plan.Forest.Count>0,"Accept a forest into the world plan");
        }
        else Click(d.BackToPlan);
        for(int i=0;i<100 && d.Busy;i++)Pause();
        Check(!d.Busy && d.DraftView==null && d.Seed.Value==42173 && d.Artwork.IsEffectivelyEnabled,"Return to the same world settings");
        Check(before==w.TestWorldJson() && events==w.BookModel.ToJson() && decor==w.DecorModel.ToJson(),"Navigation and preview preserve unsaved work");
        if(sketch){d.TitleBox.Text="Painted Coast";d.Move.IsChecked=true;}
        Click(d.Generate);
        for(int i=0;i<700 && d.Busy;i++)Pause();
        if(d.Failure!=null)throw d.Failure;
        Pump(launch);Pause();
        var generated=w.TestWorldJson();
        Click(w.OverviewTab);Pause();panel=w._overview;Pump(panel.Pending);Pause();
        var current=panel.Picker.SelectedIndex;view=panel.View;
        var selected=view.Selected;
        foreach(var m in view.World.Maps)foreach(var s in m.Warnings)log(s);
        Check(view.World.Maps.Count==4 && view.World.Maps.All(m=>m.Image!=null && m.Links.Count>0 && m.Warnings.Count==0),"All four live maps render with reciprocal links");
        Snap(w,Path.Combine(folder,"generated.png"));
        if(sketch)
        {
            var openMask=new Engine.Picture(5,5);var closedMask=new Engine.Picture(5,5);
            for(int j=0;j<5;j++)closedMask.Bgra[(j*5+2)*4+3]=255;
            Check(MainWindow.SketchWindow.LostRoute(openMask,closedMask,[new(0,2),new(4,2)]).Count==5,"Detect and trace a newly blocked route");
            Check(w.Save(),"Save initial terrain sheets before the patch");
            var decorBefore=w.DecorModel.ToJson();
            Click(panel.PaintWorld);Pause();
            var lab=w.SketchDialog;
            Check(lab!=null,"Open live landscape");
            lab.Size.Value=3;lab.Tool.SelectedIndex=(int)MainWindow.Ink.Protect;
            lab.BeginStroke(new(31,5),false);lab.Finish();
            var guard=lab.Current.Protected.First();
            int GuardTile(MainWindow window)
            {
                var land=lab.Land.Base;
                int n=land.At(guard.X,guard.Y);var local=land.Local(n,guard);
                var field=window.World.Map(lab.Land.World.Maps[n].Id);
                return field.GetTiles()[local.Y*field.Width+local.X];
            }
            int beforeGuard=GuardTile(w);
            lab.Size.Value=9;lab.Tool.SelectedIndex=(int)MainWindow.Ink.Land;
            lab.BeginStroke(new(22,5),false);lab.Drag(new(32,5));Pump(lab.Pending);
            Check(lab.Frames>0 && !lab.Apply.IsEnabled,"Render live shore before release");
            Snap(lab,Path.Combine(folder,"drag.png"));
            int frames=lab.Frames;
            for(int x=33;x<=42;x++)lab.Drag(new(x,5));
            Pump(lab.Pending);
            Check(lab.Frames>frames && !lab.Apply.IsEnabled,"Continue across seam in the same drag");
            Snap(lab,Path.Combine(folder,"drag2.png"));
            lab.Finish();
            Check(!lab.Current.Paint.ContainsKey(guard) && lab.Current.Paint.Keys.Select(p=>lab.Land.Base.At(p.X,p.Y)).Distinct().Count()>=2,"Cross a seam without touching protection");
            lab.Tool.SelectedIndex=(int)MainWindow.Ink.River;
            lab.Channel.SelectedIndex=2;
            lab.BeginStroke(new(10,3),false);lab.Drag(new(21,3));lab.Drag(new(26,3));
            Pump(lab.Pending);
            Check(lab.Current.Paint.Any(k=>k.Key.X>30 && k.Value.Wet==1) && !lab.Current.Paint.ContainsKey(guard),"Live split delta extends past the tip and respects guards");
            Snap(lab,Path.Combine(folder,"delta.png"));
            lab.Finish();lab.Recall(2);Pump(lab.Pending);
            Check(lab.Current.Paint.Values.All(g=>g.Wet!=1) && lab.Apply.IsEnabled,"Undo river restores live land preview");
            var draftBytes=lab.DraftBytes();
            lab.Roll("Biomes",12345);
            Check(lab.Current.Paint.Values.Any(g=>g.Biome!=0),"Reroll unlocked biome layer");
            lab.Recall(2);
            Check(lab.Current.Paint.Values.All(g=>g.Biome==0),"Restore prior draft");
            lab.ReadDraft(draftBytes);
            Check(lab.Current.Protected.Contains(guard) && lab.DraftBytes().SequenceEqual(draftBytes),"Draft round trip preserves the paint, locks and guard");
            Snap(lab,Path.Combine(folder,"stroke.png"));
            Pump(lab.Pending);if(lab.Failure!=null)throw lab.Failure;
            Check(lab.Apply.IsEnabled && w.TestWorldJson()==generated,"Preview leaves original intact");
            Snap(lab,Path.Combine(folder,"after.png"));
            Pump(lab.Save());if(lab.Failure!=null)throw lab.Failure;
            Pause();Pump(panel.Pending);
            var changed=w.TestWorldJson();
            Check(lab.Accepted && changed!=generated,"Commit world brush");
            Check(GuardTile(w)==beforeGuard,"Protected shore keeps its tile ID after applying");
            w.ShowEditor();Pause();
            Check(w.Save(),"Save world sketch");
            var saved=w.TestWorldJson();var savedMarks=w.DecorModel.ToJson();
            var reload=new MainWindow(new GameDataChoice("Test","",assets)){Width=1400,Height=860};
            reload.Show();Pump(reload.Ready);Pump(reload.Open(reload.OpenNode));Pause();
            Check(reload.TestWorldJson()==saved && reload.DecorModel.ToJson()==savedMarks && GuardTile(reload)==beforeGuard,"Reopen painted world with the same terrain and protection result");
            Click(reload.OverviewTab);Pause();Pump(reload._overview.Pending);Pause();
            reload._overview.Picker.SelectedIndex=current;
            Pump(reload._overview.Pending);Pause();
            Check(reload._overview.PaintWorld.IsEnabled && reload._overview.View.World.Maps.Any(m=>m.Id==selected.Id),"Select the saved world for editing");
            Check(reload._overview.View.World.Maps.All(m=>m.Image!=null),"Reopened map artwork renders");
            Snap(reload,Path.Combine(folder,"reopened.png"));
            Click(reload._overview.PaintWorld);Pause();
            var reopened=reload.SketchDialog;
            Check(reopened!=null && reopened.Current.Protected.Contains(guard),"Project restores brush protection without loading a draft");
            reopened.Tool.SelectedIndex=(int)MainWindow.Ink.Release;
            reopened.BeginStroke(guard,false);reopened.Finish();
            Check(reopened.Apply.IsEnabled && !reopened.Current.Protected.Contains(guard),"Unprotect without changing terrain");
            Pump(reopened.Save());Pause();
            Check(reopened.Accepted && reload.DecorModel.ToJson()!=savedMarks && reload.TestWorldJson()==saved,"Apply protection alone");
            Pump(reload.UndoStep(true));Pause();
            Check(reload.DecorModel.ToJson()==savedMarks,"Undo a protection-only edit");
            reload.ShowEditor();reload.Close();
            Pump(w.UndoStep(true));
            Check(w.TestWorldJson()==generated && w.DecorModel.ToJson()==decorBefore,"One undo restores all regions");
            Pump(w.UndoStep(false));Check(w.TestWorldJson()==changed,"Redo restores the landscape");
            Pump(w.UndoStep(true));Click(w.OverviewTab);Pause();panel=w._overview;Pump(panel.Pending);Pause();
            view=panel.View;selected=view.Selected;
        }
        panel.Picker.SelectedIndex=current==0?1:0;Pump(panel.Pending);
        Check(view.World.Maps.All(m=>m.Image!=null),"Other world renders");
        panel.Picker.SelectedIndex=current;Pump(panel.Pending);
        var next=view.World.Maps.First(m=>m!=selected);
        view.Select(next,true);view.Activate(next);Pause();
        Check(w.OpenNode==next.Node && generated==w.TestWorldJson(),"Edit neighbor without losing generated changes");
        if(sketch)
        {
            Click(w.BuildMode);Pause();Pump(w.Shapes.SamplesReady);Pause();
            var build=w.Shapes;Click(build.Catalog[2]);Pause();
            Check(build.BuildWorkspace && build.HouseTool.SelectedIndex==2 && w.MapGrid.Ghost!=null,"Build catalog shows a castle ghost");
            Snap(w,Path.Combine(folder,"build.png"));
            Click(build.Catalog[-2]);Pause();
            Check(build.Style=="Bridges & tunnels" && build.CrossTool.SelectedIndex==1 && w.MapGrid.Ghost==null,"Switch to tunnel without a stale ghost");
            w.TestKey(Avalonia.Input.Key.Escape);Pause();
        }
        Click(w.PaintMode);Pause();
        var painter=w.Shapes;
        Click(painter._quick["Structures"]);Pause();
        Check(painter.HouseTool.IsEffectivelyVisible && painter.Style=="Structures","Show building options on the map");
        var grid=w.MapGrid;
        Check(!painter.HasMaterial("Polish field") && !painter.HasMaterial("Wilderness"),"Keep full-field operations out of Paint");
        grid.TestPress(new(29,14),false);grid.TestDrag(new(31,16));Pump(painter.Pending);
        Check(painter.CanvasMap.Overlay!=null && !painter.ApplyButton.IsEnabled,"Show blocked footprint while dragging");
        grid.TestRelease(new(31,16));Pump(painter.Pending);
        Check(painter.CanvasMap.Overlay!=null && painter._count.Text.Contains("Move inward"),"Explain rejected footprint after release");
        Snap(w,Path.Combine(folder,"blocked.png"));
        painter.UndoMask();Pump(painter.Pending);
        Check(painter.CanvasMap.Overlay==null,"Undo clears the warning");
        grid.TestPress(new(1,1),false);grid.TestRelease(new(1,1));Pump(painter.Pending);
        Check(painter.CanvasMap.Overlay!=null && !painter.ApplyButton.IsEnabled,"Flag a blocked click too");
        painter.UndoMask();Pump(painter.Pending);
        Check(painter.ClearSite.IsChecked!=true && painter.MakeHomes.IsChecked!=true,"Site clearing and interiors start off");
        grid.TestPress(new(16,16),false);grid.TestRelease(new(16,16));Pump(painter.Pending);
        Check(!painter.ApplyButton.IsEnabled && painter._count.Text.Contains("Clear site"),"Explain scenery protection before clearing");
        painter.UndoMask();Pump(painter.Pending);
        painter.ClearSite.IsChecked=true;Pump(painter.Pending);
        foreach(int y in new[]{16,20,12,24,8})
        foreach(int x in new[]{16,20,12,24,8})
        {
            grid.TestPress(new(x,y),false);grid.TestRelease(new(x,y));Pump(painter.Pending);
            log($"House {x},{y} {painter.Output.Count} {painter._count.Text}");
            if(painter.ApplyButton.IsEnabled)goto ready;
            painter.UndoMask();Pump(painter.Pending);
        }
        ready:
        Snap(w,Path.Combine(folder,"house.png"));
        Check(painter.ApplyButton.IsEnabled && painter.Output.Values.Any(v=>v.Design!=null && v.Terrain=="structure") && painter.HomeLots.Count==0,"Place a house without adding an interior");
        Click(painter.ApplyButton);Pump(w.PaintCommit);Pause();
        log("Build result "+w.StateText);
        Check(w.DecorModel.ToJson()!=decor && w.TestWorldJson()!=generated,"Apply house on the map");
        if(sketch)
        {
            Click(w.BuildMode);Pause();var kit=w.Shapes;Pump(kit.SamplesReady);Click(kit.PiecesTab);
            Click(kit.Catalog[23]);Pause();
            for(int y=2;y<30 && !kit.ApplyButton.IsEnabled;y+=3)
            for(int x=2;x<30 && !kit.ApplyButton.IsEnabled;x+=3)
            {
                grid.TestPress(new(x,y),false);grid.TestRelease(new(x,y));Pump(kit.Pending);
                if(!kit.ApplyButton.IsEnabled){kit.UndoMask();Pump(kit.Pending);}
            }
            Check(kit.ApplyButton.IsEnabled,"Place modular pillar on generated ground");
            var cell=kit.Output.First(k=>k.Value.Piece!=null).Key;
            int mapId=w.OpenNode.Id;
            Click(kit.ApplyButton);Pump(w.PaintCommit);Pause();
            Click(w.OverviewTab);Pause();panel=w._overview;Pump(panel.Pending);
            Click(panel.PaintWorld);Pause();
            var brush=w.SketchDialog;
            int index=brush.Land.World.Maps.FindIndex(m=>m.Id==mapId);
            var origin=brush.Land.Base.Origin(index);
            var tile=new Avalonia.PixelPoint(origin.X+cell.X,origin.Y+cell.Y);
            brush.Tool.SelectedIndex=(int)MainWindow.Ink.Water;
            brush.BeginStroke(tile,false);brush.Finish();Pump(brush.Pending);
            Check(brush.Land.Keep.Contains(tile) && !brush.Current.Paint.ContainsKey(tile),"World painting protects modular pieces");
            brush.Close();Pause();
        }
    }
}
