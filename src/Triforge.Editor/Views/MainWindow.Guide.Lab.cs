using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;

namespace Triforge.Editor.Views;

public sealed partial class MainWindow
{
    // Each entry is an actual lesson in the editor's reference, not a simulated quiz.
    private static readonly Dictionary<string,string> WalkthroughTopics=new()
    {
        ["Start"]="Your first map", ["Stamp"]="Tiles, layers and sampling", ["Paint"]="Paint a path",
        ["Build"]="Place a building", ["Generate"]="Preview a landscape", ["Events"]="Place and select sprites",
        ["World"]="Read World Overview", ["Maps"]="Place dungeon doors and entrances", ["Campaign"]="Track progress across maps",
        ["Enemies"]="Create a custom enemy variant", ["Attacks"]="Build a first ranged attack",
        ["Art"]="Edit existing artwork and animation timing", ["Database"]="Create an inventory item and put it in a chest",
        ["Testing"]="Test your adventure"
    };
    private Window _labWindow, _coachWindow;
    internal Window LearningLabWindow=>_labWindow;
    internal Window LearningCoachWindow=>_coachWindow;

    private Lesson WalkthroughFor(string section)
    {
        var title=WalkthroughTopics.GetValueOrDefault(section);
        return GuideLessons.FirstOrDefault(l=>l.Title==title) ?? GuideLessons.First(l=>l.Section==section);
    }

    private void OpenLearningLab(string section=null,string topic=null)
    {
        if(_labWindow is {IsVisible:true})_labWindow.Close();
        var cards=GuideCards;
        var choice=new ComboBox{Name="LabChoice",ItemsSource=cards.Select(c=>c.Title).ToArray(),HorizontalAlignment=HorizontalAlignment.Stretch};
        var panel=new StackPanel{Spacing=12}; var recipes=new ComboBox{Name="LabRecipe",HorizontalAlignment=HorizontalAlignment.Stretch}; Lesson selected=null;
        var heading=new TextBlock{Text="Choose a walkthrough",FontSize=24,Classes={"title"},TextWrapping=TextWrapping.Wrap};
        var start=new Button{Name="LabLive",Content="Start in the real editor",Classes={"gold"},HorizontalAlignment=HorizontalAlignment.Stretch};
        var read=new Button{Name="LabRealEditor",Content="Read the full reference",HorizontalAlignment=HorizontalAlignment.Stretch};
        string Current()=>cards[Math.Max(0,choice.SelectedIndex)].Section; Lesson thisRecipe()=>selected;
        void Refresh(bool listChanged=false)
        {
            var card=cards[Math.Max(0,choice.SelectedIndex)];
            var available=CourseLessons.Where(l=>l.Section==card.Section||l.Title==WalkthroughTopics.GetValueOrDefault(card.Section)).ToArray();
            if(listChanged){var wanted=topic??WalkthroughFor(card.Section).Title; topic=null; recipes.ItemsSource=available.Select(l=>l.Title).ToArray();recipes.SelectedIndex=Math.Max(0,Array.FindIndex(available,l=>l.Title==wanted));}
            var lesson=available[Math.Clamp(recipes.SelectedIndex,0,available.Length-1)];selected=lesson;
            panel.Children.Clear();
            var goal=new TextBlock{Text=lesson.Title,FontSize=21,FontWeight=FontWeight.Bold,TextWrapping=TextWrapping.Wrap};
            var screenshot=new Button{Name="LabShowScreenshot",Content="View full editor screenshot",HorizontalAlignment=HorizontalAlignment.Stretch};screenshot.Click+=(_,_)=>ShowGuideScreenshot(card.Section,_labWindow);
            panel.Children.Add(new Border{Background=Ui.Island2,CornerRadius=new CornerRadius(10),Padding=new Thickness(14),
                Child=new StackPanel{Spacing=9,Children={GuidePicture(card,132),screenshot,new TextBlock{Text=card.Section.ToUpperInvariant(),Foreground=Ui.Brush(card.Accent),FontWeight=FontWeight.Bold},goal,new TextBlock{Text=lesson.Intro,TextWrapping=TextWrapping.Wrap}}}});
            var first=new TextBlock{Text=lesson.Steps.FirstOrDefault(),TextWrapping=TextWrapping.Wrap,Foreground=Ui.Cream,FontSize=15};
            panel.Children.Add(new Border{Background=Ui.Island,CornerRadius=new CornerRadius(8),Padding=new Thickness(13),Child=new StackPanel{Spacing=6,Children={new TextBlock{Text="FIRST ACTION",Foreground=Ui.Brush(card.Accent),FontWeight=FontWeight.Bold},first}}});
            panel.Children.Add(new TextBlock{Text="You'll use the actual editor. Follow the small on-screen guide, and use Undo or Cancel if you're experimenting. Practice on a spare project when making changes.",Foreground=Ui.Muted,FontSize=13,TextWrapping=TextWrapping.Wrap});
        }
        choice.SelectionChanged+=(_,_)=>Refresh(true); recipes.SelectionChanged+=(_,_)=>{if(recipes.SelectedIndex>=0)Refresh();};
        read.Click+=(_,_)=>{string selected=Current();_labWindow.Close();OpenGuide(selected);};
        start.Click+=(_,_)=>{string selected=Current();var recipe= thisRecipe();_labWindow.Close();GuideWindow?.Close();WalkthroughAction=BeginRealWalkthrough(selected,recipe);};
        var content=new StackPanel{Spacing=12, Margin=new Thickness(22),Children={heading,new TextBlock{Text="Learn a feature by using it, one action at a time.",Foreground=Ui.Muted,TextWrapping=TextWrapping.Wrap},choice,recipes,panel}};
        var footer=new StackPanel{Spacing=7,Margin=new Thickness(12),Children={start,read}};
        var layout=new DockPanel{Children={Docked(footer,Dock.Bottom),new ScrollViewer{Content=content,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled}}};
        _labWindow=new Window{Title="GD Editor • Guided walkthroughs",Width=560,Height=650,MinWidth=390,MinHeight=350,WindowStartupLocation=WindowStartupLocation.CenterOwner,ShowInTaskbar=false,Content=layout};
        _labWindow.Closed+=(_,_)=>_labWindow=null;
        TitleChrome.Dialog(_labWindow);FitGenerator(_labWindow);
        choice.SelectedIndex=Math.Max(0,Array.FindIndex(cards,c=>c.Section==section));
        _labWindow.Show(GuideWindow??this);
    }

    internal Task WalkthroughAction=Task.CompletedTask;
    private async Task BeginRealWalkthrough(string section,Lesson chosen=null)
    {
        _endPractice?.Invoke();_coachWindow?.Close();
        if((chosen==null||chosen.Title==WalkthroughFor(section).Title) && (section is "Start" or "Stamp" or "Paint" or "Build" or "Generate" or "Events"))
        {
            ShowEditor();
            await ChangeWorkspace(section switch{"Paint"=>1,"Generate"=>2,"Build"=>3,"Events"=>4,_=>0});
            // ChangeWorkspace already checks drafts, available maps, and asks before leaving work.
            StartPractice(section switch{"Start"=>"Stamp","Stamp"=>"Stamp tiles","Events"=>"Placement",_=>section});
            return;
        }
        var lesson=chosen??WalkthroughFor(section);
        ShowWalkthroughCoach(lesson,section);
        if(section=="World")ShowOverview();
        else if(section=="Maps")await EnterDungeonOverview();
        else if(section=="Campaign")ShowCampaign();
        else if(section is "Enemies" or "Attacks" or "Art" or "Database")
        {
            var chapter=Course.FirstOrDefault(c=>c.Topics.Contains(lesson.Title));
            string category=chapter==null?"Enemies":CourseDatabaseCategory(chapter,lesson)??"Enemies";
            await EditDatabase(category,0);
        }
        else ShowEditor();
    }

    private void ShowWalkthroughCoach(Lesson lesson,string section,Action returnToCourse=null)
    {
        var card=CardFor(section);
        int step=0;
        var progress=new TextBlock{Name="CoachProgress",Foreground=Ui.Brush(card.Accent),FontWeight=FontWeight.Bold};
        var instruction=new TextBlock{Name="CoachInstruction",FontSize=17,TextWrapping=TextWrapping.Wrap,LineHeight=24};
        var previous=new Button{Name="CoachPrevious",Content="Previous"};
        var next=new Button{Name="CoachNext",Content="Next action",Classes={"gold"}};
        var done=new Button{Name="CoachClose",Content=returnToCourse==null?"Close walkthrough":"Return to course"};
        var actions=new WrapPanel{ItemSpacing=8,LineSpacing=6,Children={previous,next,done}};
        var content=new StackPanel{Spacing=12,Margin=new Thickness(16),Children={
            new TextBlock{Text=lesson.Title,FontSize=20,Classes={"title"},TextWrapping=TextWrapping.Wrap},
            GuidePicture(card,62),progress,
            new ProgressBar{Name="CoachBar",Minimum=0,Maximum=lesson.Steps.Length,Height=6},
            new Border{Background=Ui.Island2,CornerRadius=new CornerRadius(9),Padding=new Thickness(12),Child=instruction},
            new TextBlock{Text="Do this in the real editor, then click Next action. Nothing is edited automatically. If the database is open, close it to return to the course.",Foreground=Ui.Muted,TextWrapping=TextWrapping.Wrap,FontSize=12}}};
        var bar=(ProgressBar)content.Children[3]; actions.Margin=new Thickness(12,6,12,12);
        var body=new DockPanel{Children={Docked(actions,Dock.Bottom),new ScrollViewer{Content=content,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled}}};
        void Refresh(bool listChanged=false){progress.Text=$"ACTION {step+1} OF {lesson.Steps.Length}";bar.Value=step+1;instruction.Text=lesson.Steps[step];previous.IsEnabled=step>0;next.Content=step+1==lesson.Steps.Length?"Finish":"Next action";}
        previous.Click+=(_,_)=>{step=Math.Max(0,step-1);Refresh();};
        void Finish(){_coachWindow?.Close();returnToCourse?.Invoke();}
        next.Click+=(_,_)=>{if(step+1>=lesson.Steps.Length)Finish();else{step++;Refresh();}};
        done.Click+=(_,_)=>Finish();
        // A separate non-modal window also works beside the modal Database.
        var coach=_coachWindow=new Window{Title="GD Editor • Walkthrough coach",Width=390,Height=460,MinWidth=320,MinHeight=300,ShowInTaskbar=true,WindowStartupLocation=WindowStartupLocation.Manual,
            Topmost=returnToCourse!=null,Position=new PixelPoint(((Window)this).Position.X+(int)Math.Max(24,Width-430),((Window)this).Position.Y+90),Content=body};
        EventHandler editorClosed=(_,_)=>coach.Close();
        Closed+=editorClosed;
        coach.Closed+=(_,_)=>{Closed-=editorClosed;if(_coachWindow==coach){_coachWindow=null;if(returnToCourse!=null)_endPractice?.Invoke();}};
        TitleChrome.Dialog(coach);
        Refresh();coach.Show();
    }
}
