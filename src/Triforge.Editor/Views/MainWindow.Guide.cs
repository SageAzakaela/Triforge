using Avalonia;
using Triforge.Editor.Engine;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;

namespace Triforge.Editor.Views;

public sealed partial class MainWindow
{
    // Keep the reference with the editor, including in standalone/offline builds.
    private sealed record Lesson(string Section, string Title, string Intro, params string[] Steps)
    {
        internal string CommandOp { get; init; }
    }
    private static readonly Lesson[] Lessons =
    [
        new("Start", "Your first map", "Start on a disposable project field. The practice prompts follow the editor as you work. They never press buttons for you.",
            "From Stamp choose Map → New map → Outside, or open an outside map in the map list. Use F5 for ground.",
            "Try Select in Stamp, sample a terrain patch, place a sprite, paint a path, build a house, then preview a generated landscape. Each chapter offers practice on your own map.",
            "If the tabs are disabled, turn on Tools → Paint and Generate workflows. Use Help → Guided tour for a tour of the Stamp screen."),
        new("Start", "Arrange your workspace", "Keep this guide open beside the editor. Ctrl+F1 brings it back to your current task. F1 opens the list of keys.",
            "Drag the tool panel heading across the middle of the editor or use Dock right / Dock left. Drag the divider beside the map to resize the panel. Double-click the divider to reset its width.",
            "In Stamp, drag the horizontal divider between tiles and maps. Press S to inspect, F4 to hide or show the inspector. Drag the inspector edge to resize it or choose Pop out for a separate window.",
            "Paint and Generate also offer Bar below. Pin favorite brushes in Paint. Use Tab to show or hide their settings. Return to Side panel for the full list.",
            "Help → Reset workspace layout restores the left dock and side panel. Your pins and map edits stay in place."),
        new("Start", "Move around the map", "The shared controls stay above the map in the authoring workflows.",
            "Use − and + to zoom, F or Ctrl+0 to fit the map. Ctrl+1 through Ctrl+8 select exact zoom levels. The grid button or Ctrl+G toggles tile lines. Events always show the grid.",
            "In Stamp or Paint hold Space and drag to pan. Click the map to return keyboard focus after editing a setting.",
            "Use View → Interface size to change the size of the editor itself. This is separate from map zoom."),
        new("Stamp", "Inspect before editing", "Find out what a spot contains before choosing a tool. A single inspection click leaves the map intact.",
            "Choose Stamp and press S (Select). Click a tile to inspect it without painting or placing. Drag to select a region instead. S cancels the active placement brush.",
            "Press F7 for Events and select a door, character or chest. The inspector changes with the selection. Double-click to open the event editor.",
            "Press M for map details or F4 to hide the inspector. F5 goes back to ground."),
        new("Stamp", "Tiles, layers and sampling", "Stamp works directly on the selected layer. Each completed edit goes into the undo history.",
            "F5 selects the ground. F6 selects the upper layer where available, useful for roofs and arches. F7 selects events.",
            "Choose a tile in the palette, press B and drag. Shift-click extends a straight line. Ctrl or Shift+right-click opens the action menu while stamping; right-click or right-drag samples tiles. Alt-click also samples one tile. Switch back to plain right-click menus in View.",
            "To grow connected terrain from an existing patch, choose Terrain brush and right-drag a 3 × 3 or 5 × 3 sample. Drag over the map to extend it."),
        new("Stamp", "Stamp workshop and scratch canvas", "Stamp assets can sit below the map or at the side. Use Panels to choose a layout, or Auto to adapt to your screen. Drawing tools and brush settings are above the map.",
            "Search or use Jump to assets to find categories. Scroll sideways for more families and vertically inside a tile family. Drag the dock grip to give the assets or map more space.",
            "Turn on Scratch canvas for a resizable right-hand board on outdoor maps. The full-width asset library stays open; F4 switches to Inspector. Draw with the selected tiles, right-drag to erase, or Select and copy a shape. From map imports the current selected region; copy on another map, open this map, and Paste into scratch. Undo and Redo here never change the actual map.",
            "Use brush turns the scratch selection or board into your active stamp. Keep object saves a named brush under My objects. Random tiles chooses a native tile from your sampled pool for pencil, rectangle, ellipse or fill; turn it off for ordinary stamps.",
            "For event-driven changes on native outdoor ground, select a region or assemble a brush, then Make event object. In Place events add Change map area with object and choose its destination. The saved player game retains the resulting region; another object can replace it later. Objects must fit inside a matching native map."),
        new("Stamp", "Grow a sampled terrain patch", "Use the original Stamp terrain brush to repeat a connected tile family without generating new art.",
            "Choose Stamp and F5. Find a patch with a center and eight matching border/corner tiles. Choose Terrain brush, then right-drag the 3 x 3 sample. A 5 x 3 sample can include inward corners.",
            "Drag on open ground to grow the patch. It joins neighboring tiles from the sample; Ctrl+Z undoes the whole stroke.",
            "For dirt, lakes, cliffs and hills without sampling, switch to Paint instead. Use Tiles > Vanilla to restrict new art to native tiles."),
        new("Stamp", "Place and select sprites", "Use the sprite toolbar to see what you are placing. Objects do not multiply while you are trying to select them.",
            "Switch to Place events (F7), then click Enemies, People, Traps or Browse to open the thumbnail palette. Search for a name and choose a card. Native and custom variants appear together; unavailable sprites have an explanation.",
            "Click an empty map tile once. The Events layer opens automatically, and the tool returns to Select. Turn Repeat on only when placing several copies intentionally.",
            "Right-click a clear tile and choose Place here / spawn to open the same palette at that location. A selected thumbnail goes directly there.",
            "S or Esc cancels placement. Click an existing object to select it; drag to move it, double-click to edit it, Ctrl+Z to undo."),
        new("Stamp", "Right-click actions and map selection", "The click and the drag have different purposes.",
            "Ctrl or Shift + right-click while stamping opens commands for the clicked place. In Select or Events, right-click normally. Open an event, place a sprite, copy, paste, inspect a door or play from here.",
            "Right-drag in a Stamp drawing tool samples a tile block. Alt-click takes one tile. In Paint and Build right-drag still removes part of the active draft.",
            "Select (S) never duplicates or stamps an object. Drag from an empty tile to select a region or drag an existing selection to move it."),
        new("Paint", "Paint a path", "Open Paint with T on a field. The toolbar shows the selected brush and whether each stroke is direct or part of a draft.",
            "Choose Terrain → Path. Pick Freehand (B), Rectangle (R) or Ellipse (O). Use [ and ] to adjust stroke width when available.",
            "With Apply each stroke on, release to change the map and undo with Ctrl+Z. Turn it off before drawing to combine strokes in a preview.",
            "In a draft, right-drag to subtract, or undo one stroke. Enter applies. Esc leaves the tool and asks about unapplied work. In a text box, Esc first returns focus to the map."),
        new("Paint", "Choose native or expanded terrain", "Most smart brushes work in both tile styles. Choose the visual language before drawing.",
            "In Stamp use the Tile style selector. Vanilla uses the original 16 × 16 tiles. Native+ completes missing 16 × 16 combinations from original 8 × 8 graphics and collision types. Expanded also permits new blends and regional artwork.",
            "Open Paint. Terrain includes Dirt path, Lake, Cliff, Hills & ramps, shore and other landforms. Hover a brush for its function. Choose Freehand, Rectangle or Ellipse.",
            "Paint uses selected shape, width and density. Leave room for banks and cliffs. An occupied event or solid tile may prevent a stroke; read the feedback rather than repeatedly clicking.",
            "In direct mode each released stroke applies. In draft mode review the result, subtract with right-drag, then Apply. Done leaves the brush. Ctrl+Z undoes a committed stroke."),
        new("Paint", "Hills, cliffs and ramps", "In Paint, choose Terrain and Hills & ramps. Start with Rectangle on a broad patch of open ground.",
            "Choose a level from 1 to 7. A single stroke makes a sheer cliff. Draw a smaller, higher shape inside it for each terrace. Leave two or three tiles between edges for a grassy shelf.",
            "For a quick mountain, choose Terraced hill and select the highest level. A 28 by 28 square can fit seven tiers. Smaller shapes make fewer.",
            "Raise one level and Lower one level preserve the differences between selected heights. Continue cliff off map opens selected raised boundary tiles; Close cliff at map edge closes them again. Match neighboring heights yourself.",
            "In the Terrain generator increase Mountain ridges for irregular ridges and open edges, or set it to zero for conventional closed hills. Height is the maximum tier, not a guarantee of a peak.",
            "With Open ramp, drag from the base all the way onto the summit. Show ledges and crossings marks solid rock in red and ramps in gold. Flatten to ground restores the soil.",
            "In World Overview, paint Height or Mountain ridge. Enable Sheer sides for a continuous wall. Leave it off for stepped terrain."),
        new("Paint", "Biomes and vegetation", "Search the brush library for a material, or choose Nature to browse plants and regional ground.",
            "Try Grove for trees or Saplings, Ferns and Flowers for smaller details. Adjust density where offered. Start on walkable ground with space for the whole plant.",
            "Use the biome brush to pick a species or collection. On Dark World fields start with Classic. Extended offers alternate looks.",
            "Use Regions to blend ground across strokes. Check shores, ramps and doors before applying changes near paths."),
        new("Paint", "Repair a patch", "Adjust a small part of a landscape without rerolling the world.",
            "Choose Erase plants to remove vegetation. Use Reset ground for a larger repair and check the selected floor first.",
            "Try Blend on rough edges. Shuffle rearranges vegetation. Use Original to compare, then switch back to the preview to apply. Reroll and Previous are available for shuffling.",
            "If nothing changes, check which cells the tool can edit. Try a wider area and read the message above Apply. Protected cells may be skipped."),
        new("Build", "Place a building", "Build works on outside project fields. It selects the lower layer so you can place a footprint.",
            "Choose Prefabs, then Kakariko house or Kakariko shop. Move the pointer over open ground. Click for a standard building or drag for a custom footprint.",
            "Leave space at the entrance and avoid water, existing doors and blocked ground. Read the notice above Apply if placement fails.",
            "Inspect the roof, finish and height. Right-click to remove a placement from the draft. Apply when ready and try the doorway in Test play."),
        new("Build", "Pieces and crossings", "Use individual parts for custom architecture or place a crossing as a single feature.",
            "Open Parts. Drag to draw a wall or roof, then add details. Right-drag to remove pieces from the draft.",
            "In Parts choose a region: Castle, Village, Eastern Ruins, Death Mountain, Lost Woods, Desert, Lake & Wetlands or Dark World. Paint streets, repeat wall sections and place whole native-art objects. Right-drag a panel to lift the complete object.",
            "Castle includes North, South, East and West wall faces, wide wall sections, and directional corners. Smart castle wall paints full-width native-scale architecture, turns and joins automatically; Rectangle creates a thick perimeter and a right-drag opens a gate. Use Prefabs for native castle frontage or Parts to draw a fortress and courtyard by hand. Regional pieces use art from your game; balconies and cliff facades are decorative, not new elevation or travel systems. Use Hills & ramps, linked buildings and Events for real elevation and travel.",
            "Under Prefabs choose Bridge for a water crossing or Tunnel for a passage through high ground. Leave clear walkable land at each end.",
            "Apply and walk the route from both sides. Inspect the approaches as well as the crossing itself."),
        new("Generate", "Preview a landscape", "Pick a generator by how much of the project you want to change.",
            "Wilderness works inside a drawn shape. Choose Rectangle and drag on an outside field. Review the result and change the settings before applying.",
            "Terrain previews a whole field. Choose a preset and seed, then adjust terrain and detail. Lock the parts you want to keep before rerolling.",
            "Use Polish field for existing marked shores, paths or cliffs. In Native+ it rebuilds the same contour with original-art corner combinations; check the preview and Apply. It stays unavailable until there is compatible terrain on the field."),
        new("Generate", "Preview native terrain and change the seed", "Generate builds a larger landscape rather than a brush stroke.",
            "Choose Generate > Terrain for a whole editable field, or Wilderness for a selected area. In Vanilla, the native generator uses existing game tiles. Native+ completes missing original-art combinations for smoother banks and cliff faces.",
            "Choose a preset and seed. Change the mountain ridge height, water, paths, vegetation or structures in the available controls. Lock the features to keep when rerolling.",
            "Inspect the boundaries, slopes and walkability. Apply commits the result; Cancel discards only this preview. Return to Stamp Select to inspect or adjust existing objects."),
        new("Generate", "Villages and encounters", "Add a settlement or place enemies in a selected area.",
            "Open Village on an editable field. Allow room for houses and doorsteps. Check the preview and the option for interiors before applying.",
            "Use Encounters to place enemies. Set the count above zero to populate the area. Review routes and keep spawn points clear.",
            "Return to Stamp and use Events to inspect individual residents or enemies. Test the map before saving."),
        new("Generate", "Worlds, dungeons and caves", "World creates connected outdoor maps. Dungeon and Cave make linked rooms.",
            "Choose World. Check which world is selected and whether the operation adds or replaces maps. Start small, change a setting and review the map boundaries and crossings in the preview.",
            "Record the seed and settings you like. Apply only after checking the target. A world change can affect several maps at once.",
            "Terrain and World generate natural landscapes. Use Build to place regional landmarks and tunnels where you want them. Existing construction remains editable in Build.",
            "For interiors, choose Dungeon or Cave. Review the entrance and route through the rooms. Check locks, enemies and treasure before creating them."),
        new("World", "Work with neighboring maps", "Keep your active map outlined while seeing the surrounding areas in context.",
            "Choose Neighbors: Full in the map toolbar (N toggles the view). Edges shows only connecting strips; Off returns to a single map. Fit frames the visible neighborhood. Zoom or pan across the artwork.",
            "In Select, click a neighboring map to open it where you clicked. In Stamp, Pencil can paint native lower tiles on neighbors; each completed stroke is undoable. Right-click a neighboring map for map actions and linked interiors.",
            "Right-click an entrance or a linked generated building and choose Enter. An explicit event transfer marks its arrival tile. Alt+Left returns to the previous map and scroll position. Visiting is an editor navigation action, not a playtest."),
        new("World", "Directly edit World Overview", "Stamp and change the original map tiles across a connected world without opening every individual map.",
            "In World Overview select a map or choose All visible maps for cross-border edits. Choose tile / stamp opens the original asset browser, Map brush imports your current map tool, and Sample (I) can grab a region from the map itself.",
            "Stamp (B) applies the current sample; Erase (E) restores destination ground, with [ and ] to change its width. Select (V) returns to navigation. A drag is one undoable edit even when it crosses map borders.",
            "Right-click a destination for its map actions or linked interiors. Undo and Redo affect the real project maps. Paint world opens the existing procedural world sketch tools, and Save writes the project."),
        new("World", "Read World Overview", "See how your maps fit together and find gaps in travel routes.",
            "Open World Overview from the top tabs or Pages menu. Choose a world. Fit World frames the whole layout. Zoom in and select a map to see its neighbors and connection warnings.",
            "Toggle names, boundaries, entrances and collision to check a crossing. Adjacent edges alone do not guarantee a walkable route.",
            "Double-click a map to open it. Check both ends of a connection and test the route in play."),
        new("Story", "Find original game interactions", "Explore all quests searches the whole world. Use the list above it to narrow the results to people, bosses, room puzzles, treasure, doors, text or story state.",
            "Scripts have editable commands. Game entries are references to the loaded game. Some share a sprite, a gift or a line of text. Check the location and the notes before changing a shared resource.",
            "Select a game entry to highlight its location. Follow related scenes or nearby entrances below. Use Edit on map for props and chests, or select a line to edit its shared wording. A table assignment alone does not prove a sign or tile is present.",
            "A chest, a dungeon completion flag or a switch can be checked from a different map. Choose Place a new conditional event, select the destination map and click a free tile. Write dialogue and apply. This checks state when the event runs. Opening the chest by itself does not start it."),
        new("Story", "Plan a story across maps", "Story Overview opens on your map. The menu above the picture finds maps by name, folder or ID, even places without events.",
            "Check several locations and choose Show selected, or use Whole world. The list stays in scope. The graph also includes events linked directly to those places. Focus links isolates one event.",
            "On map lists the objects and exits. Click a tile to add an event. Drag a custom pin or a card onto a tile to move it. For a different destination, choose Whole world, then open the destination from the map menu and drag the source card there. Undo restores its map and coordinates.",
            "Drag a card to empty graph space to rearrange it for this session. Arrange resets the layout. Drag a card onto another card to review a connection from page 1. Use Connect to pick a different source page.",
            "Append call runs commands here. Enable page after adds a saved switch so the destination page can run there. Original scenes stay at their native locations and can unlock a custom page. Try conditions previews which page wins under your assumptions."),
        new("Story", "Events and connections", "Start with a place on the map or look for an existing event in Story Overview.",
            "In Stamp press F7 and select an event. Open Story Overview to follow related events, switches and conditions.",
            "Select a card and read the trigger, requirements and actions. A shared switch can relate two cards without making one call the other.",
            "Check common events under Tools. For uncommon actions, inspect the original commands before changing a scene."),
        new("Story", "Puzzles and doors", "Open a room, then Story Overview → Puzzles to inspect how environmental objects interact.",
            "Look for torches, switches and blocks. Identify the input and the door it should affect. Check each group separately when a room has multiple puzzles.",
            "Test the unsolved state, solve just one group and confirm only its intended door changes. For persistent puzzles, save in play and revisit the room."),
        new("Story", "Read event thumbnails", "The large picture shows the actor, a map location or a command symbol for shared events. The small colored badge shows what starts that page.",
            "Look for footprints for player touch, an arrow through a door for map entry, a speech bubble for Action and a sword for a hit. Type a trigger name into the event search field to narrow the list.",
            "Select an event. Each page has its own picture and trigger. The last page whose conditions are met runs. Drag a divider to widen either side. Double-click a divider to reset both panels."),
        new("Story", "Test a puzzle", "Make a group from a room’s torches, floor switches or movable blocks. Choose its shutter or key door and how many inputs must be active.",
            "Select Blocks can hold floor switches to let a block count. Leave it off for a switch only Link can hold. Objects at the same coordinates on different floors are independent.",
            "In the group graph choose Test this room. The game opens a temporary copy with a lamp, magic and keys. Watch the inputs here, then check the door. A solved lock still needs its key.",
            "Stop the test and start a new one after edits. Each test begins with fresh saves. To check remembered solutions across sessions, play the project with the same save slot."),
        new("Story", "Enemy traits", "Open Database, choose Enemies, then duplicate one into Enemy Studio. Scroll to Traits under Stats and drops.",
            "Try Charging and Fire together. The summary shows how the traits multiply the base numbers. Huge and Tiny replace each other. Clear traits leaves stats and palettes alone.",
            "Place your variant on a map and test the encounter in game. The comparison shows the base artwork. Tints and abilities take effect in play."),
        new("Story", "People and enemies", "Use the inspector to find an individual character. Use the database to review shared definitions.",
            "In Events select a villager or shopkeeper. Open NPC Studio from the available actions or Story Overview. Check the dialogue, personality and shop inventory.",
            "Open Database with F8 to review characters and enemy variants. Preview palettes, stats and drops. Check whether the edit affects a shared character before saving.",
            "Use Resources to trace pictures and sounds. Tools also contains Game texts, Switches and Variables."),
        new("Finish", "Keep or undo your work", "A preview, an applied map edit and a saved project are three different stages.",
            "When switching tabs with an active draft, keep editing to stay put. Apply & switch commits the preview when it is valid. Discard & switch drops only the pending preview.",
            "In Stamp use Ctrl+Z to undo or Ctrl+Y to redo. In draft mode undo first affects the current strokes. Direct strokes already changed the map.",
            "Ctrl+S saves applied edits. For a separate copy, use Save as in Stamp. Check Tools → What I changed before sharing."),
        new("Finish", "Test your adventure", "Use a short walk to verify more than the artwork.",
            "In Stamp choose Events and right-click to set the start on your own map. The gold star marks the starting spot.",
            "F9 runs Test play with applied edits, including unsaved changes. Walk up ramps, pass under roofs and try both directions of each door.",
            "Use Tools → Check my game to look for issues. Save the project separately after playtesting.")
    ];

    private static readonly Lesson[] CampaignLessons = [
        new("Campaign", "Build your campaign on the map", "Choose a map, then Events (F7). The map stays at the center of event authoring.",
            "Double-click an empty tile to create an event. Double-click an existing event to edit its pages, appearance, conditions and commands.",
            "Each page describes one state of the event. The last page whose conditions are met is active. A trigger says when that page's commands run.",
            "Apply the event, save the project and use Test play to check it in game."),
        new("Campaign", "Track progress across maps", "Campaign holds progress flags, variables, shared events and a searchable index of event states.",
            "Add a progress flag such as Found the key. In a map event, use Control switches to turn it on. Another map's event page can require that flag.",
            "Use a variable for a changing number, such as reputation. Select it in Campaign to see where events read or write it.",
            "Use an event's self switches A–D for changes that belong only to that event, such as a chest that has already opened. Event states shows those page conditions.",
            "Campaign lists the definitions used by your game. Their values change during play."),
        new("Campaign", "Reuse shared events", "A shared event holds commands that many map events can call.",
            "Open Campaign → Shared events → Manage shared events. Choose New, give it a name and add commands.",
            "Use Call common event from any map event to run that sequence. Choose an autorun or parallel trigger only when it should run while a switch is on."),
        new("Campaign", "Characters and enemies", "Place an event on the map and edit its appearance, movement and command list.",
            "Use the event's own movement for a scripted character, or game behavior for the selected native enemy. Test the result in game.",
            "Database (F8) contains shared character and enemy definitions. Check whether a change should affect this event or a shared definition."),
        new("Campaign", "Puzzles and doors", "Rooms can keep their existing puzzle groups while you build campaign events on the map.",
            "Open a room and use its puzzle controls to choose torches, switches, blocks and the door they affect.",
            "Test each group separately. Use a campaign switch when a solved puzzle should enable an event on another map.")
    ];
    private IEnumerable<Lesson> GuideLessons => FullGuide(LegacyStoryEnabled);

    internal Window GuideWindow;
    private Action<string> _guideTopic;

    private void OpenGuide(string requested = null, bool home = false)
    {
        var topic = requested ?? (PlanOn ? "Maps" : _campaignView != null ? "Campaign" : _storyView != null ? "Story" : _overview != null ? "World" :
            EventsOn && !LegacyStoryEnabled ? "Events" :
            GenerateMode.IsChecked == true ? "Generate" : BuildMode.IsChecked == true ? "Build" :
            PaintMode.IsChecked == true ? "Paint" : "Stamp");
        if (GuideWindow != null) { _guideTopic(home ? "Home" : topic); GuideWindow.Activate(); return; }

        var search = new TextBox { Name = "GuideSearch", PlaceholderText = "Search the guide…", Margin = new Thickness(8) };
        AutomationProperties.SetName(search,"Search the editor guide");
        var results = new TextBlock { Name = "GuideResults", Foreground = Ui.Muted, FontSize = 12, Margin = new Thickness(10,0,10,6), TextWrapping = TextWrapping.Wrap };
        var chapters = new StackPanel { Spacing = 3, Margin = new Thickness(8,0,8,10) };
        var index = new ScrollViewer { Content = chapters, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
        var lab = new Button { Name = "GuideLearningLab", Content = "Hands-on walkthroughs", Classes = { "gold" }, Margin = new Thickness(8,8,8,0), HorizontalAlignment = HorizontalAlignment.Stretch };
        lab.Click += (_,_) => OpenLearningLab(topic);
        var homeButton = new Button { Name="GuideHome", Content=Ui.WithText(Ui.Map,"Guide home"), Margin=new Thickness(8,8,8,0), HorizontalAlignment=HorizontalAlignment.Stretch };
        var sidebarHead = new StackPanel { Children = { homeButton, lab, search, results } };
        var side = new DockPanel { Width = 226, Background = Ui.Island, Children = { Docked(sidebarHead,Dock.Top), index } };
        var page = new StackPanel { Spacing = 14, Margin = new Thickness(24,20) };
        var reading = new ScrollViewer { Content = page, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
        var window = GuideWindow = new Window
        {
            Title = "GD Editor • Learn", Width = 1100, Height = 760, MinWidth = 640, MinHeight = 420,
            WindowStartupLocation = WindowStartupLocation.CenterOwner, ShowInTaskbar = false,
            Content = new DockPanel { Background = Ui.Bg, Children = { Docked(side,Dock.Left),reading } }
        };
        var links = new Dictionary<Lesson,ToggleButton>();
        var chapterGroups=new Dictionary<string,Expander>();
        IBrush Tint(string section) => section switch
        {
            "Stamp" => _modeColors[StampMode], "Paint" => _modeColors[PaintMode],
            "Build" => _modeColors[BuildMode], "Generate" => _modeColors[GenerateMode], _ => Ui.Gold
        };
        TextBlock Text(string value,double size = 15) => new() { Text = value, FontSize = size, TextWrapping = TextWrapping.Wrap };
        void Home()
        {
            page.Children.Clear();reading.Offset=default;
            foreach(var link in links.Values)link.IsChecked=false;
            foreach(var expander in chapterGroups.Values)expander.IsExpanded=false;
            var headline=Text("Make your own adventure",30);headline.Classes.Add("title");
            var heroText=new StackPanel{Spacing=8,Children={new TextBlock{Text="WELCOME TO GD EDITOR",FontWeight=FontWeight.Bold,Foreground=Ui.Gold},headline, Text("Choose what you want to make. Learn one workflow at a time, then build it in the actual editor.",16)}};
            var start=new Button{Content="Start / resume the guided creator tour",Classes={"gold"},HorizontalAlignment=HorizontalAlignment.Left};
            start.Click+=(_,_)=>{window.Close();StartTour();};heroText.Children.Add(start);
            var hero=new Border{Background=Ui.Island2,Padding=new Thickness(19),CornerRadius=new CornerRadius(12),BorderBrush=Ui.Line,BorderThickness=new Thickness(1),Child=heroText};
            page.Children.Add(hero);
            page.Children.Add(Text("Explore the tools",22));
            var cards=new UniformGrid{Name="GuideCards",Columns=2};
            foreach(var card in GuideCards)
            {
                var label=Text(card.Title,19);label.FontWeight=FontWeight.SemiBold;
                var subtitle=Text(card.Subtitle,13);subtitle.Foreground=Ui.Muted;
                var badge=Text(card.Section.ToUpperInvariant(),11);badge.Foreground=Ui.Brush(card.Accent);badge.FontWeight=FontWeight.Bold;
                var art=GuidePicture(card,132);
                var info=new StackPanel{Spacing=6,Children={art,badge,label,subtitle}};
                var button=new Button{Name="GuideCard"+card.Section,Content=info,HorizontalContentAlignment=HorizontalAlignment.Stretch,HorizontalAlignment=HorizontalAlignment.Stretch,Margin=new Thickness(4),Padding=new Thickness(11),MinHeight=218};
                button.Click+=(_,_)=>OpenLearningLab(card.Section);cards.Children.Add(button);
            }
            void FitCards(){cards.Columns=window.ClientSize.Width-side.Width>=600?2:1;}
            EventHandler<SizeChangedEventArgs> resize=(_,_)=>FitCards();
            cards.AttachedToVisualTree+=(_,_)=>{window.SizeChanged+=resize;FitCards();};
            cards.DetachedFromVisualTree+=(_,_)=>window.SizeChanged-=resize;
            page.Children.Add(cards);
            var refButton=new Button{Content="Browse detailed reference / use search",HorizontalAlignment=HorizontalAlignment.Left};
            refButton.Click+=(_,_)=>Browse(topic);page.Children.Add(refButton);
        }
        void Read(Lesson lesson)
        {
            page.Children.Clear();
            reading.Offset = default;
            if (lesson == null)
            {
                page.Children.Add(Text("No matching pages. Try fewer words, or clear the search to browse every chapter."));
                return;
            }
            foreach (var (item,b) in links) b.IsChecked = item == lesson;
            if(chapterGroups.TryGetValue(lesson.Section,out var group))group.IsExpanded=true;
            var section = Text(lesson.Section.ToUpperInvariant(),13);
            section.Foreground = Tint(lesson.Section);
            var heading = Text(lesson.Title,23);
            heading.Name = "GuideTitle";
            heading.FontWeight = FontWeight.Bold;
            var intro=new StackPanel{Spacing=9,Children={section,heading,Text(lesson.Intro,16)}};

            page.Children.Add(new Border{Background=Ui.Island2,CornerRadius=new CornerRadius(11),Padding=new Thickness(16),Child=intro});
            if (CardFor(lesson.Section) is {} card)
            {
                var demo = new Button { Name="GuideDemo", Content="Start a hands-on walkthrough", Classes={"gold"}, HorizontalAlignment=HorizontalAlignment.Stretch };
                demo.Click+=(_,_)=>OpenLearningLab(lesson.Section,lesson.Title); page.Children.Add(demo);
                var screenshot=new Button{Name="GuideShowScreenshot",Content="View actual editor screenshot"};screenshot.Click+=(_,_)=>ShowGuideScreenshot(card.Section,window);page.Children.Add(screenshot);
            }
            var actions = new WrapPanel { ItemSpacing = 6, LineSpacing = 6 };
            string practiceKey = lesson.Title switch
            {
                "Grow a sampled terrain patch" => "Terrain sample",
                "Place and select sprites" => "Placement",
                "Right-click actions and map selection" => "Context",
                "Tiles, layers and sampling" => "Stamp tiles",
                "Choose native or expanded terrain" => "Terrain paint",
                "Hills, cliffs and ramps" => "Hills",
                "Preview native terrain and change the seed" => "Generate",
                _ => lesson.Section is "Stamp" or "Paint" or "Build" or "Generate" && lesson == Lessons.First(x=>x.Section==lesson.Section) ? lesson.Section : null
            };
            if (practiceKey != null)
            {
                var practice = new Button { Name = "PracticeLesson", Content = "Practice " + practiceKey, Classes = { "gold" } };
                practice.Click += (_,_) =>
                {
                    window.Close();
                    ShowEditor();
                    StartPractice(practiceKey);
                };
                actions.Children.Add(practice);
                page.Children.Add(Text("Practice uses your current map. Only your own edits change it.",13));
            }
            if (lesson.Title is "Test a puzzle" or "Puzzles and doors" or "Read event thumbnails" or "Plan a story across maps" or "Enemy traits")
            {
                bool enemies = lesson.Title == "Enemy traits", puzzles = lesson.Title is "Test a puzzle" or "Puzzles and doors";
                var go = new Button { Content = enemies ? "Open Database" : puzzles ? "Open Puzzles" : "Open Story Overview", Classes = { "gold" } };
                go.Click += (_,_) =>
                {
                    if (enemies) { window.Close(); _ = EditDatabase(); return; }
                    if (puzzles && _open?.Kind == MapKind.Room) _puzzleRoom = _open.Id;
                    ShowStory(_storyId,puzzles);
                };
                actions.Children.Add(go);
            }
            var keys = new Button { Content = "Keyboard shortcuts" };
            if (lesson.Section is "World" or "Maps")
            {
                var go=new Button { Content=lesson.Section=="World"?"Open World Overview":"Open Dungeon Overview",Classes={"gold"} };
                go.Click+=(_,_)=>{window.Close();if(lesson.Section=="World")ShowOverview();else DungeonOverviewAction=EnterDungeonOverview();};
                actions.Children.Add(go);
            }
            if (lesson.Section is "Events" or "Campaign" or "Testing" || lesson.CommandOp != null)
            {
                var go = new Button { Name = "GuideMapEvents", Content = "Map events", Classes = { "gold" } };
                go.Click += (_, _) => { window.Close(); CampaignAction = EnterMapEvents(); };
                actions.Children.Add(go);
                var globals = new Button { Name = "GuideCampaignGlobals", Content = "Campaign globals" };
                globals.Click += (_, _) => { window.Close(); ShowCampaign(); };
                actions.Children.Add(globals);
            }
            if (lesson.Section is "Enemies" or "Attacks" or "Art" or "Database")
            {
                var database = new Button { Name = "GuideOpenDatabase", Content = "Open Database", Classes = { "gold" } };
                database.Click += (_, _) => { window.Close(); _ = EditDatabase(); };
                actions.Children.Add(database);
            }
            keys.Click += (_,_) => ShowKeys();
            actions.Children.Add(keys);
            page.Children.Add(actions);
            var steps=new StackPanel{Spacing=9};
            var more=new StackPanel{Spacing=9,Margin=new Thickness(0,6,0,0)};
            int n=0;
            foreach(var step in lesson.Steps)
            {
                var number=new Border{Width=32,Height=32,CornerRadius=new CornerRadius(16),Background=Tint(lesson.Section),VerticalAlignment=VerticalAlignment.Top,
                    Child=new TextBlock{Text=(++n).ToString(),Foreground=Ui.Ink,FontWeight=FontWeight.Bold,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center}};
                var line=Text(step,15);line.LineHeight=21;
                var row=new DockPanel{Children={Docked(new Border{Margin=new Thickness(0,0,12,0),Child=number},Dock.Left),line}};
                var panel=new Border{Background=Ui.Island,CornerRadius=new CornerRadius(9),Padding=new Thickness(13),Child=row};
                if(n<=3||lesson.CommandOp!=null)steps.Children.Add(panel);else more.Children.Add(panel);
            }
            page.Children.Add(Text("How to do it",20));page.Children.Add(steps);
            if(more.Children.Count>0)page.Children.Add(new Expander{Header=$"More detail ({more.Children.Count} additional steps)",Content=more,IsExpanded=false,HorizontalAlignment=HorizontalAlignment.Stretch});
            var adjacent=GuideLessons.Where(p=>p.Section==lesson.Section).ToArray();
            int lessonIndex=Array.IndexOf(adjacent,lesson);
            var nav=new WrapPanel { ItemSpacing=8,LineSpacing=5 };
            if(lessonIndex>0){var back=new Button{Content="Previous lesson"};back.Click+=(_,_)=>Read(adjacent[lessonIndex-1]);nav.Children.Add(back);}
            if(lessonIndex>=0&&lessonIndex+1<adjacent.Length){var forward=new Button{Content="Next: "+adjacent[lessonIndex+1].Title};forward.Click+=(_,_)=>Read(adjacent[lessonIndex+1]);nav.Children.Add(forward);}
            page.Children.Add(nav);
        }
        void Browse(string selected)
        {
            var words = (search.Text ?? "").Split(' ',StringSplitOptions.RemoveEmptyEntries);
            links.Clear();
            chapterGroups.Clear(); chapters.Children.Clear();
            string section = null; StackPanel groupItems=null;
            foreach (var item in GuideLessons)
            {
                string body = $"{item.Section} {item.Title} {item.Intro} {string.Join(" ",item.Steps)}";
                if (!words.All(word=>body.Contains(word,StringComparison.OrdinalIgnoreCase))) continue;
                if (section != item.Section)
                {
                    section = item.Section;
                    var label=Text(section,13);label.FontWeight=FontWeight.SemiBold;
                    groupItems=new StackPanel{Spacing=3,Margin=new Thickness(2,3,2,5)};
                    var expander=new Expander{Header=label,Content=groupItems,IsExpanded=words.Length>0||selected==section,HorizontalAlignment=HorizontalAlignment.Stretch};
                    chapterGroups[section]=expander;chapters.Children.Add(expander);
                }
                var link = new ToggleButton { Content = Text(item.Title,13), HorizontalAlignment = HorizontalAlignment.Stretch,
                    HorizontalContentAlignment = HorizontalAlignment.Left, Padding = new Thickness(7,6) };
                link.Click += (_,_) => Read(item);
                groupItems.Children.Add(link);
                links.Add(item,link);
            }
            results.Text = words.Length == 0 ? $"{links.Count} topics · Ctrl+F to search" : $"{links.Count} matching topics";
            string query = (search.Text ?? "").Trim();
            var target = links.Keys.FirstOrDefault(x=>x.Section==selected)
                ?? (query.Length > 0 ? links.Keys.FirstOrDefault(x=>x.Title.Equals(query,StringComparison.OrdinalIgnoreCase)) : null)
                ?? links.Keys.FirstOrDefault();
            if(selected=="Home")Home();else Read(target);
            index.Offset = default;
            if (target != null && selected != null && selected!="Home")
            {
                var link = links[target];
                Avalonia.Threading.Dispatcher.UIThread.Post(() => link.BringIntoView(), Avalonia.Threading.DispatcherPriority.Loaded);
            }
        }
        _guideTopic = s => { search.Text = ""; Browse(s); };
        homeButton.Click+=(_,_)=>_guideTopic("Home");
        search.TextChanging += (_,_) => Browse(null);
        window.KeyDown += (_,e) =>
        {
            if (e.Key == Key.Escape) { window.Close(); e.Handled = true; }
            if (e.Key == Key.F && e.KeyModifiers.AsCtrl() == KeyModifiers.Control) { search.Focus(); search.SelectAll(); e.Handled = true; }
        };
        window.Closed += (_,_) => { GuideWindow = null; _guideTopic = null; };
        TitleChrome.Dialog(window);
        FitGenerator(window);
        window.Show(this);
        Browse(home ? "Home" : topic);
    }
}
