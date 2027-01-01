using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using Triforge.Editor.Views;

namespace Triforge.Editor;

internal static partial class SelfTest
{
    private static void CreatorOnboardingTest(MainWindow w,string folder,Action<string> log)
    {
        int count=0;
        void Check(bool ok,string message){if(!ok)throw new Exception(message);log($"PASS {++count:00}: {message}");}
        void Settle()=>Pump(Task.Delay(100));
        T Find<T>(Window window,string name) where T:Control=>window.GetVisualDescendants().OfType<T>().First(c=>c.Name==name);
        void Click(Window host,string name){Find<Button>(host,name).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));Settle();}
        void Shot(string name){Settle();Snap(w,Path.Combine(folder,name+".png"));}
        string testSettings=Path.Combine(folder,"tour-settings");Directory.CreateDirectory(testSettings);MainWindow.GameFolderOverride=testSettings;
        string book=w.BookModel.ToJson(),terrain=w.DecorModel.ToJson();int journal=w.JournalCount;
        w.Width=1024;w.Height=768;Settle();
        w.StartTour();Settle();
        Check(w.TourShown&&w.TourStep==0&&Find<TextBlock>(w,"TourHeading").Text.Contains("your way"),"Default tour opens the creator welcome");
        Shot("01-welcome");
        string[] all=w.TestCourseIds();Check(all.Length==19&&all.Distinct().Count()==19,"19 unique chapters");
        foreach(var (style,preferred) in new[]{("Exacttiles","stamp"),("Customartwork","custom"),("Smarttools","paint"),("Mixed","stamp")})
        {
            Click(w,"TourStyle"+style);
            var ids=w.TestCourseIds();
            Check(ids[1]==preferred&&ids.Order().SequenceEqual(all.Order()),style+" recommends its preferred workflow without removing any chapter");
        }
        var topics=w.TestCourseTopics();Check(topics.Distinct().Count()>=60,"At least sixty distinct real lessons resolve");
        Click(w,"TourNext");
        var current=Find<ComboBox>(w,"TourChapterChoice");
        Check(current.ItemCount==19,"Complete chapter index available from every chapter");
        for(int c=0;c<all.Length;c++)
        {
            Find<ComboBox>(w,"TourChapterChoice").SelectedIndex=c;Settle();
            var combo=Find<ComboBox>(w,"TourRecipeChoice");
            for(int i=0;i<combo.ItemCount;i++)
            {
                combo.SelectedIndex=i;
                Check(Find<Button>(w,"TourPractice").IsEnabled,$"{c+1}:{i+1} {combo.SelectedItem} offers practice");
            }
        }
        w.Width=900;w.Height=600;Settle();
        var rect=w.TestTourBubble();
        Check(rect.Width>0&&rect.Height>0&&rect.X>=0&&rect.Y>=0&&rect.Right<=w.Bounds.Width+1&&rect.Bottom<=w.Bounds.Height+1,"Tour fits a compact window");
        Shot("02-compact");
        w.Width=1400;w.Height=860;Settle();
        void Chapter(string id)
        {
            Find<ComboBox>(w,"TourChapterChoice").SelectedIndex=Array.IndexOf(w.TestCourseIds(),id);Settle();
        }
        Chapter("paint");Shot("03-paint");
        Chapter("events");Shot("04-events");
        Chapter("stamp");Click(w,"TourPractice");Pump(w.WalkthroughAction);Settle();
        Check(!w.TourShown&&w.LearningCoachWindow?.IsVisible==true&&w.StampMode.IsChecked==true&&Find<TextBlock>(w,"FirstEditHint")!=null,"Stamp practice opens real workspace, coach and live guidance");
        var coach=w.LearningCoachWindow;Click(coach,"CoachNext");
        Check(Find<TextBlock>(coach,"CoachProgress").Text.Contains("ACTION 2"),"The coach advances the actual selected lesson");
        Snap(coach,Path.Combine(folder,"05-coach.png"));
        Click(coach,"CoachClose");Check(w.TourShown,"Return to course resumes the selected chapter");
        foreach(var (chapter,category) in new[]{("custom","Tilesets"),("enemies","Enemies"),("attacks","Enemies"),("items","Items"),("resources","Music")})
        {
            Chapter(chapter);string opened=null;
            w.TestDatabaseWindow=db=>{opened=db.CategoryShown;db.Show();Settle();Snap(db,Path.Combine(folder,"06-"+chapter+".png"));db.Close();};
            Click(w,"TourPractice");Pump(w.WalkthroughAction);
            Check(opened==category,chapter+" goes to the correct database category ("+opened+")");
            w.TestDatabaseWindow=null;
            coach=w.LearningCoachWindow;Check(coach?.IsVisible==true,"Coach remains after closing the database");
            Click(coach,"CoachClose");Check(w.TourShown,"Database coach returns to the course");
        }
        Chapter("world");Click(w,"TourPractice");Pump(w.WalkthroughAction);
        Check(w.LearningCoachWindow?.IsVisible==true&&w._overview!=null,"World lesson opens real overview");
        Click(w.LearningCoachWindow,"CoachClose");Check(w.TourShown,"World coach returns to course");
        Chapter("testing");Click(w,"TourClose");Check(!w.TourShown&&w.TestTourSeen,"Closing the course is remembered");
        w.StartTour();Settle();Check(w.TourStep==19,"Replaying the course resumes the last chapter");
        w.EndTour();w.ShowEditor();
        Check(w.BookModel.ToJson()==book&&w.DecorModel.ToJson()==terrain&&w.JournalCount==journal,"Course navigation and opening/canceling practice do not edit project data or journal");
        log($"Creator onboarding complete: {count} checks.");
    }
}
