using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Triforge.Editor.Engine;

namespace Triforge.Editor.Views;

/// <summary>First-run course and replayable onboarding. Drawing preferences affect recommendation order, never project settings.</summary>
public sealed partial class MainWindow
{
    private sealed record CourseChapter(string Id, string Section, string Name, string Purpose, params string[] Topics);
    private static readonly CourseChapter[] Course =
    [
        new("workspace","Start","Get comfortable","Set up a project and arrange the workspace before editing.","Choose a project and a starting point","Arrange your workspace","Move around the map"),
        new("stamp","Stamp","Tile-by-tile craft","Exact tiles, samples, brushes, layers and a scratch canvas.","Tiles, layers and sampling","Numbered layers and collision","Stamp workshop and scratch canvas","Inspect before editing","Grow a sampled terrain patch","Right-click actions and map selection"),
        new("custom","Art","Bring your own tiles","Load your own PNG tile art and assign collision; paint it in Stamp.","Use custom PNG tiles on your maps"),
        new("paint","Paint","Smart terrain","Choose tile style, then brush paths, lakes, cliffs, hills and plants.","Choose native or expanded terrain","Paint a path","Hills, cliffs and ramps","Biomes and vegetation","Repair a patch"),
        new("build","Build","Build places","Place buildings and their interiors, or assemble native regional pieces.","Place a building","Pieces and crossings"),
        new("generate","Generate","Generate, then refine","Use previews, seeds and controls for fields, settlements, encounters and worlds.","Preview a landscape","Preview native terrain and change the seed","Villages and encounters","Worlds, dungeons and caves"),
        new("world","World","Connect your maps","Navigate neighbors and use the editable World Overview.","Work with neighboring maps","Read World Overview","Directly edit World Overview"),
        new("rooms","Maps","Shape dungeon rooms","Carve walls, paint floors, use pits, railings, furniture and traps.","Carve and paint a dungeon room","Place dungeon objects and traps","Check layers, collision and crossings"),
        new("dungeons","Maps","Link and explore dungeons","Connect rooms, floors and exterior entrances; inspect the whole dungeon.","Create maps and organize locations","Place dungeon doors and entrances","Connect two maps with a door","Navigate Dungeon Overview"),
        new("place","Events","Place people, enemies and objects","Use the Place events ribbon, thumbnails and Select to avoid clones.","Place and select sprites","Make your first map event","Place secrets and quick events","Read loaded-game objects and shared content"),
        new("events","Events","Author real events","Use appearance, triggers, conditions, pages, movement and commands.","Make your first map event","Write dialogue and edit it on the map","Choose when an event runs","Build state pages that change over time","Make a treasure chest that opens once","Create choices, branches and reusable command blocks","Move characters and stage a short scene","Appearance and material on one event"),
        new("campaign","Campaign","Build quests and puzzles","Connect progress across maps through flags, variables, shared events and puzzle groups.","Track progress across maps","Use variables for counters and thresholds","Reuse shared events","Find an event state and inspect its dependencies","Puzzles and doors"),
        new("database","Database","Understand the database","Edit reusable definitions without accidentally changing every placement.","Choose the scope of a database edit","Edit game texts or write independent dialogue","Configure the player, items and title screen"),
        new("enemies","Enemies","Enemy Studio","Make a reusable variant, adjust stats, traits, animations and borrowed native behavior.","Create a custom enemy variant","Keep native movement and animation","Borrow native enemy behavior","Choose movement tactics deliberately","Add traits and understand stacked effects","Place the custom enemy you actually edited","Read enemy previews and test movement","Override one encounter or make it peaceful"),
        new("attacks","Attacks","Attack planner","Create readable melee and projectile phases, then rehearse and test encounters.","Build a first ranged attack","Build telegraphed melee and lunges","Lead Link with predictive aiming","Make rings, spirals and bullet-hell phases","Replay, scrub and test a pattern","Assign reusable attacks and inherited defaults","Change an attack during an event sequence"),
        new("items","Database","Item Maker","Make a reward or tool, choose its visual appearance and combine behaviors.","Create an inventory item and put it in a chest","Combine parts into a tool or weapon","Design an elemental item or grappling hook","Summon an ally or give a weapon an impact effect"),
        new("art","Art","Sprites and animation","Edit existing visuals or import your own sprite sheet, then set named animation clips.","Import an enemy sprite sheet","Select irregular frames and adjust their anchor","Set up several animations and native poses","Understand original colors and shared palettes","Edit existing artwork and animation timing"),
        new("resources","Database","Audio, resources and screens","Manage shared media, title screen, HUD and player settings.","Replace music or sounds and trace resources","Configure the player, items and title screen","Customize HUD and menus"),
        new("testing","Testing","Play, check and share","Test applied edits and drafts, verify connections and save or share.","Test your adventure","Test an event draft without saving it first","Test switches, variables and multiple event states","Playtest an encounter on the real map","Keep or undo your work"),
    ];
    private static readonly Lesson[] CourseExtras =
    [
        new("Stamp","Numbered layers and collision","Keep terrain, overhead art, and your own decorative layers independent.",
            "In Stamp, select ground (F5), upper (F6), or a numbered layer from the layer picker. Open Layers + to create or manage additional layers.",
            "Give your added layers useful names. The added layers are visual overlays, not new collision layers. Use the native ground/upper layer for passage and game collisions.",
            "Paint a small patch on the selected layer, then hide or select another layer to see what belongs where. Undo restores the edit. Test walking through and beneath your art."),
        new("Maps","Navigate Dungeon Overview","See every floor and move between connected rooms and exteriors.",
            "Open or generate a dungeon, then select Dungeon Overview at the top of the editor (under Pages on narrower windows). Choose a dungeon and floor if prompted.",
            "Click a room to open it for editing. Use the floor controls for upper and lower levels; follow stairs and linked room doors.",
            "Use Exterior or an actual entrance link to go to the connected outdoor map. Alt+Left returns to the prior map. A decorative doorway is not a travel event."),
        new("Events","Place secrets and quick events","Use native interactive objects and reusable event templates instead of drawing a placeholder.",
            "Choose Place events (F7). Open the Place or Browse palette and choose Secrets, or use the map action menu to browse placeable events.",
            "Choose an available secret or interactive object thumbnail. Place it on the relevant tile, using Select to inspect and move it afterwards.",
            "Edit the event or native object to configure its destination or reward. Test the interaction and whether it persists when returning to the map."),
        new("Database","Customize HUD and menus","Review the shared game screens independently of the current map.",
            "Open Database and choose HUD to inspect the available interface controls. Preview any changes before keeping them.",
            "Choose Menus & title or System to configure the title and menu appearance with supported controls and your own resources.",
            "Use Cancel to leave the existing project unchanged, or OK to keep your changes. Test a fresh game, then save the project deliberately."),
        new("Events","Appearance and material on one event","Customize an individual event without changing every use of its sprite.",
            "Choose Place events, press S, and double-click an editable event (or an empty tile to make one).",
            "Open its appearance options. Choose its sprite or own pictures and animations. Open Material & shader to adjust its visual effects.",
            "Set opacity, hue, saturation or other supported effects independently of a shared palette. Use page effects for light and other supported settings; preview the result.",
            "Apply only when satisfied. Use Test draft to check the effect, page conditions and movement on the real map."),
        new("Enemies","Borrow native enemy behavior","Keep the appearance separate from the native AI, movement and combat.",
            "Open Database > Enemies. Duplicate an enemy into Enemy Studio so your variant is independent of base definitions.",
            "Find Native behavior and choose a supported donor. Keep the variant's own look and edit its stats and traits separately.",
            "Choose native movement or additional tactics as needed. Add an attack plan only if you want extra planned attacks.",
            "Place the variant using Place events. Test how it faces, walks and attacks in the actual game; not every enemy supports every native AI.")
    ];
    private string _courseStyle = "Mixed";
    private string _courseTopic;
    private CourseChapter[] CourseOrder()
    {
        var first = _courseStyle switch
        {
            "Exact tiles" => new[]{"stamp","custom","paint","build","generate"},
            "Custom artwork" => new[]{"custom","stamp","paint","build","generate"},
            "Smart tools" => new[]{"paint","build","generate","stamp","custom"},
            _ => new[]{"stamp","paint","build","generate","custom"}
        };
        return new[]{Course[0]}.Concat(first.Select(id=>Course.First(c=>c.Id==id)))
            .Concat(Course.Skip(6)).ToArray();
    }
    private IEnumerable<Lesson> CourseLessons => GuideLessons;
    private Lesson[] Recipes(CourseChapter chapter) => chapter.Topics.Select(t => CourseLessons.First(l=>l.Title==t)).ToArray();
    internal bool TourShown => _tourLayer?.IsVisible == true;
    internal int TourStep => _tourStep;
    private void SaveTourPosition(bool seen = false)
    {
        var s=ReadSettings();s.TourStyle=_courseStyle;
        s.TourChapter=_tourStep > 0 ? CourseOrder()[Math.Min(_tourStep-1,Course.Length-1)].Id : null;
        if(seen)s.TourSeen=true;
        WriteSettings(s);
    }
    internal void StartTour()
    {
        if(_tourLayer==null)return;
        var s=ReadSettings();_courseStyle=s.TourStyle??"Mixed";
        int at=Array.FindIndex(CourseOrder(),c=>c.Id==s.TourChapter);
        _tourStep=at+1;_courseTopic=null;ShowTourStep();
    }
    private void HideCourse()
    {
        if(_tourLayer!=null){_tourLayer.IsVisible=false;_tourLayer.Children.Clear();}
        _tourBubble=null;Focus();
    }
    internal void EndTour()
    {
        SaveTourPosition(true);HideCourse();_tourStep=-1;
    }
    internal void NextTourStep()
    {
        if(_tourStep<0)return;
        if(_tourStep>=Course.Length){EndTour();return;}
        _tourStep++;_courseTopic=null;SaveTourPosition();ShowTourStep();
    }
    private void PreviousCourseStep()
    {
        if(_tourStep<=0)return;
        _tourStep--;_courseTopic=null;SaveTourPosition();ShowTourStep();
    }
    private void JumpCourse(int index)
    {
        _tourStep=Math.Clamp(index,0,Course.Length);_courseTopic=null;SaveTourPosition();ShowTourStep();
    }

    private void ShowTourStep()
    {
        if(_tourLayer==null||_tourStep<0)return;
        _tourLayer.Children.Clear();_tourLayer.IsVisible=true;
        var backdrop=new Grid{Background=new SolidColorBrush(Color.FromArgb(210,0,0,0))};
        _tourLayer.Children.Add(backdrop);
        var content=new StackPanel{Spacing=12,Margin=new Thickness(20,14)};
        var scroll=new ScrollViewer{Content=content,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
        TextBlock Text(string value,double size=14,IBrush tint=null) => new(){Text=value,FontSize=size,Foreground=tint??Ui.Cream,TextWrapping=TextWrapping.Wrap};
        Button Button(string label,string name,Action action,bool gold=false) {
            var b=new Button{Content=label,Name=name,HorizontalContentAlignment=HorizontalAlignment.Center,Padding=new Thickness(12,7)};
            if(gold)b.Classes.Add("gold");b.Click+=(_,_)=>action();return b;
        }
        var header=new StackPanel{Spacing=4,Margin=new Thickness(20,14,20,8),Children={
            Text("GD EDITOR  /  YOUR CREATOR JOURNEY",12,Ui.Gold),
            new TextBlock{Name="TourHeading",Text=_tourStep==0?"Build your game, your way":CourseOrder()[_tourStep-1].Name,FontSize=25,Classes={"title"},TextWrapping=TextWrapping.Wrap}
        }};
        var status=new TextBlock{Name="TourProgress",Text=_tourStep==0?"Choose your starting point • every workflow remains available":$"CHAPTER {_tourStep} OF {Course.Length}  •  {_courseStyle}",Foreground=Ui.Muted,TextWrapping=TextWrapping.Wrap};
        header.Children.Add(status);
        header.Children.Add(new ProgressBar{Minimum=0,Maximum=Course.Length,Value=_tourStep,Height=5});
        var footer=new WrapPanel{ItemSpacing=8,LineSpacing=5,Margin=new Thickness(18,8,18,14)};
        footer.Children.Add(Button(_tourStep==0?"Skip for now":"Close / resume later","TourClose",EndTour));
        if(_tourStep>0)footer.Children.Add(Button("Back","TourBack",PreviousCourseStep));
        footer.Children.Add(Button(_tourStep==0?"Start exploring":_tourStep==Course.Length?"Finish tour":"Next chapter","TourNext",NextTourStep,true));
        if(_tourStep>0)footer.Children.Add(Button("Start over","TourRestart",()=>JumpCourse(0)));
        if(_tourStep==0)
        {
            content.Children.Add(Text("Some creators hand-place every tile. Others import original artwork, paint with terrain brushes, or generate a starting point. None of these is the right or wrong way to make a game.",16));
            var choices=new (string Style,string Description,string Pic)[]{
                ("Exact tiles","A familiar tile palette, sampling, shapes and careful manual placement.","Stamp"),
                ("Custom artwork","Import your own tile sheets and sprites, set collision, then draw them.","Art"),
                ("Smart tools","Draw terrain and buildings or generate a draft, then refine it manually.","Paint"),
                ("Mixed","Combine any of these depending on the map and the task.","Generate")
            };
            foreach(var (style,description,pic) in choices)
            {
                var label=new StackPanel{Spacing=4,Children={Text(style+(_courseStyle==style?"  ✓":""),17,_courseStyle==style?Ui.Gold:Ui.Cream),Text(description,13,Ui.Muted)}};
                var row=new Grid{ColumnDefinitions=new ColumnDefinitions("54,*"),ColumnSpacing=12};
                var shortName=style switch{"Exact tiles"=>"TILE","Custom artwork"=>"ART","Smart tools"=>"DRAW",_=>"MIX"};
                row.Children.Add(new Border{CornerRadius=new CornerRadius(8),Height=48,Background=Ui.Deep,Child=new TextBlock{Text=shortName,FontWeight=FontWeight.Bold,Foreground=Ui.Brush(CardFor(pic).Accent),HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center}});Grid.SetColumn(label,1);row.Children.Add(label);
                var b=new Button{Name="TourStyle"+style.Replace(" ",""),Content=row,HorizontalAlignment=HorizontalAlignment.Stretch,HorizontalContentAlignment=HorizontalAlignment.Stretch,Padding=new Thickness(8),BorderBrush=_courseStyle==style?Ui.Gold:Ui.Line,BorderThickness=new Thickness(1)};
                b.Click+=(_,_)=>{_courseStyle=style;SaveTourPosition();ShowTourStep();};content.Children.Add(b);
            }
            content.Children.Add(Text("After mapping, everyone learns events, quests, dungeons, the database, enemy AI, attack plans, Item Maker, art, resources and playtesting. You can skip, revisit or practice any chapter. This tour never changes your tile style or project for you.",14,Ui.Muted));
        }
        else
        {
            var order=CourseOrder();var chapter=order[_tourStep-1];
            var chapters=new ComboBox{Name="TourChapterChoice",ItemsSource=order.Select(c=>c.Name).ToArray(),SelectedIndex=_tourStep-1,HorizontalAlignment=HorizontalAlignment.Stretch};
            chapters.SelectionChanged+=(_,_)=>{if(chapters.SelectedIndex>=0&&chapters.SelectedIndex!=_tourStep-1)JumpCourse(chapters.SelectedIndex+1);};
            content.Children.Add(chapters);
            content.Children.Add(Text(chapter.Purpose,16));
            var recipes=Recipes(chapter);
            var recipeChoice=new ComboBox{Name="TourRecipeChoice",ItemsSource=recipes.Select(l=>l.Title).ToArray(),SelectedIndex=Math.Max(0,Array.FindIndex(recipes,l=>l.Title==_courseTopic)),HorizontalAlignment=HorizontalAlignment.Stretch};
            content.Children.Add(recipeChoice);
            var preview=new StackPanel{Spacing=9};content.Children.Add(preview);
            void RefreshRecipe()
            {
                var recipe=recipes[Math.Max(0,recipeChoice.SelectedIndex)];_courseTopic=recipe.Title;preview.Children.Clear();
                var picture=CardFor(recipe.Section)??CardFor(chapter.Section);
                if(picture!=null)
                {
                    var shot=new Button{Content=GuidePicture(picture,100),HorizontalContentAlignment=HorizontalAlignment.Stretch,HorizontalAlignment=HorizontalAlignment.Stretch,Padding=new Thickness(3)};
                    ToolTip.SetTip(shot,"Open the related actual editor screenshot");
                    shot.Click+=(_,_)=>ShowGuideScreenshot(picture.Section,this);preview.Children.Add(shot);
                }
                preview.Children.Add(Text(recipe.Title,20,Ui.Gold));preview.Children.Add(Text(recipe.Intro,15));
                var practice=Button("Practice this workflow in the editor","TourPractice",()=>WalkthroughAction=PracticeCourse(chapter,recipe),true);
                practice.HorizontalAlignment=HorizontalAlignment.Stretch;preview.Children.Add(practice);
                var remaining=new StackPanel{Spacing=5};
                for(int i=0;i<recipe.Steps.Length;i++)
                {
                    var line=new Grid{ColumnDefinitions=new ColumnDefinitions("32,*"),ColumnSpacing=8};
                    line.Children.Add(Text($"{i+1:00}",13,Ui.Gold));var t=Text(recipe.Steps[i]);Grid.SetColumn(t,1);line.Children.Add(t);
                    (i==0?preview:remaining).Children.Add(new Border{Background=Ui.Island,Padding=new Thickness(9),CornerRadius=new CornerRadius(7),Child=line});
                }
                if(remaining.Children.Count>0)preview.Children.Add(new Expander{Header="Preview remaining "+remaining.Children.Count+" actions",Content=remaining});
                preview.Children.Add(Text("Work on a spare project if you're experimenting. The coach explains each action; Apply, OK and Save are always your choice.",13,Ui.Muted));
            }
            recipeChoice.SelectionChanged+=(_,_)=>RefreshRecipe();RefreshRecipe();
        }
        var shell=new DockPanel{Children={Docked(header,Dock.Top),Docked(footer,Dock.Bottom),scroll}};
        _tourBubble=new Border{Name="CreatorTour",Background=Ui.Island2,BorderBrush=Ui.Gold,BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(14),
            MaxWidth=920,MaxHeight=810,Margin=new Thickness(10),HorizontalAlignment=HorizontalAlignment.Stretch,VerticalAlignment=VerticalAlignment.Stretch,Child=shell};
        backdrop.Children.Add(_tourBubble);
    }

    private async Task PracticeCourse(CourseChapter chapter, Lesson recipe)
    {
        SaveTourPosition();HideCourse();GuideWindow?.Close();_labWindow?.Close();
        _endPractice?.Invoke();_coachWindow?.Close();
        bool resume=false;
        var section=CardFor(recipe.Section)!=null?recipe.Section:chapter.Section;
        string category=CourseDatabaseCategory(chapter,recipe);
        bool database=category!=null, databaseOpen=database;
        void ReturnToCourse()
        {
            resume=true;
            _endPractice?.Invoke();if(!databaseOpen)ShowTourStep();
        }
        ShowWalkthroughCoach(recipe,section,ReturnToCourse);
        try
        {
            if(database)await EditDatabase(category,0);
            else if(chapter.Id=="world")
            {
                await ChangeWorkspace(0);if(Shapes==null&&!GeneratorsOpen)ShowOverview();
            }
            else if(chapter.Id=="dungeons")
            {
                ShowEditor();if(recipe.Title=="Navigate Dungeon Overview")await EnterDungeonOverview(); else await ChangeWorkspace(recipe.Title=="Connect two maps with a door"?4:0);
            }
            else if(chapter.Id=="campaign")
            {
                await ChangeWorkspace(0);if(Shapes==null&&!GeneratorsOpen&&recipe.Title!="Puzzles and doors")ShowCampaign();
            }
            else
            {
                ShowEditor();
                int mode=chapter.Id switch{"paint" when recipe.Title=="Choose native or expanded terrain"=>0,"paint"=>1,"build"=>3,"generate"=>2,"place" or "events" or "enemies" or "attacks"=>4,"rooms" when _open?.Kind==MapKind.Room=>1,_=>0};
                if((mode is 1 or 3)&&!CanPaint&&!InRoomObjects)mode=0;
                await ChangeWorkspace(mode);
                string live=recipe.Title switch {
                    "Tiles, layers and sampling"=>"Stamp tiles",
                    "Grow a sampled terrain patch"=>"Terrain sample",
                    "Right-click actions and map selection"=>"Context",
                    "Place and select sprites"=>"Placement",
                    "Paint a path"=>"Paint",
                    "Hills, cliffs and ramps"=>"Hills",
                    "Place a building"=>"Build",
                    "Preview a landscape"=>"Generate",
                    _=>null};
                if(live!=null&&_coachWindow?.IsVisible==true)StartPractice(live);
            }
        }
        finally
        {
            databaseOpen=false;if(database&&resume)ShowTourStep();
        }
    }
    private static string CourseDatabaseCategory(CourseChapter chapter,Lesson recipe) => chapter.Id switch
    {
        "custom"=>"Tilesets",
        "enemies" when recipe.Title.StartsWith("Place")||recipe.Title.StartsWith("Override")=>null,
        "attacks" when recipe.Title.StartsWith("Change an attack")=>null,
        "enemies" or "attacks" or "art"=>"Enemies","items"=>"Items",
        "resources" when recipe.Title.Contains("music")=>"Music",
        "resources" when recipe.Title.StartsWith("Customize HUD")=>"HUD",
        "resources"=>"System",
        "database" when recipe.Title.Contains("texts")=>"Texts",
        "database" when recipe.Title.Contains("player")=>"Link",
        "database"=>"Enemies",_=>null
    };

    internal string[] TestCourseIds()=>CourseOrder().Select(c=>c.Id).ToArray();
    internal string[] TestCourseTopics()=>Course.SelectMany(c=>Recipes(c).Select(l=>l.Title)).ToArray();
}
