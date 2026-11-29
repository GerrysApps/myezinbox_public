using System.Reflection;
using System.Resources;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using HardMail;

internal static class Program
{
    private static int checks;

    [STAThread]
    private static int Main(string[] args)
    {
        try
        {
            new Application();
            TestResources();
            if (args.Length > 1)
                TestCompiledResources(args[1]);
            var toolbar = TestToolbar();
            var top = TestEmailTop();
            var account = TestAccount();
            if (args.Length > 0)
                RenderSamples(args[0], toolbar, top, account);
            Console.WriteLine($"PASS: {checks} icon resource, hover, book, visibility, timer and layout checks.");
            return 0;
        }
        catch (Exception exception)
        {
            Console.Error.WriteLine(exception);
            return 1;
        }
    }

    private static void Check(bool condition, string message)
    {
        checks++;
        if (!condition)
            throw new InvalidOperationException(message);
    }

    private static void Source(Image image, string name)
    {
        var expected = IconImages.Get($"images/{name}.png");
        Check(ReferenceEquals(image.Source, expected), $"Unexpected image for {image.Name}: expected {name}");
    }

    private static void TestResources()
    {
        string[] pairs = { "dowload", "_compose", "_search", "_address-book", "_settings", "_help", "_reply", "_send", "_edit", "_save", "_cancel", "_robot", "_trash" };
        foreach (string name in pairs.SelectMany(name => new[] { name, name + ".color" }).Concat(new[] { "_book.opens", "_book.closes", "_ok" }))
        {
            var source = IconImages.Get($"images/{name}.png");
            Check(source.PixelWidth > 0 && source.PixelHeight > 0 && source.IsFrozen, $"Invalid resource: {name}");
            Check(ReferenceEquals(source, IconImages.Get($"images/{name}.png")), $"Cache miss: {name}");
        }
        var send = IconImages.Get("images/_send.png");
        Check(send.PixelWidth == 64 && send.PixelHeight == 52, "Send resource aspect ratio changed");
    }

    private static MainToolbar TestToolbar()
    {
        var toolbar = new MainToolbar();
        string[] buttons = { "Download", "Compose", "Filter", "Address", "Settings", "Help" };
        string[] icons = { "dowload", "_compose", "_search", "_address-book", "_settings", "_help" };
        string[] names = { "downloadimage", "composeimage", "searchimage", "addressimage", "settingsimage", "helpimage" };
        for (int i = 0; i < buttons.Length; i++)
        {
            var button = (Button)toolbar.FindName(buttons[i] + "Button");
            var image = (Image)toolbar.FindName(names[i]);
            Source(image, icons[i]);
            Invoke(toolbar, "ButtonMouseEnter", button, null);
            Source(image, icons[i] + ".color");
            Invoke(toolbar, "ButtonMouseLeave", button, null);
            Source(image, icons[i]);
        }
        return toolbar;
    }

    private static void TestCompiledResources(string assemblyPath)
    {
        var assembly = Assembly.LoadFrom(assemblyPath);
        using var stream = assembly.GetManifestResourceStream("myezinbox.g.resources");
        using var reader = new ResourceReader(stream);
        var keys = reader.Cast<System.Collections.DictionaryEntry>().Select(entry => (string)entry.Key).ToHashSet(StringComparer.Ordinal);
        string[] pairs = { "dowload", "_compose", "_search", "_address-book", "_settings", "_help", "_reply", "_send", "_edit", "_save", "_cancel", "_robot", "_trash" };
        foreach (string name in pairs.SelectMany(name => new[] { name, name + ".color" }).Concat(new[] { "_book.opens", "_book.closes", "_ok" }))
            Check(keys.Contains($"images/{name}.png"), $"Missing compiled application resource: {name}");
    }

    private static EmailTop TestEmailTop()
    {
        var top = new EmailTop();
        top.SetupTop(new PkeeMail());
        top.LabelApplied = () => { };
        Check(top.BookButton.Visibility == Visibility.Hidden && top.DeleteButton.Visibility == Visibility.Hidden, "Collapsed header spacing changed");
        foreach (bool open in new[] { false, true, false, true })
        {
            top._open = open;
            top.BookButtonLeave(top.BookButton, null);
            Source(top.bookimage, open ? "_book.opens" : "_book.closes");
            top.BookButtonEnter(top.BookButton, null);
            Source(top.bookimage, open ? "_book.closes" : "_book.opens");
        }
        SetHover(top.BookButton, true);
        foreach (bool open in new[] { true, false, true, false })
        {
            top._open = open;
            top.RefreshBookImage();
            Source(top.bookimage, open ? "_book.closes" : "_book.opens");
        }
        SetHover(top.BookButton, false);
        top._open = true;
        top.ViewClick(true);
        Check(top.ReplyButton.Visibility == Visibility.Visible && top.LabelButton.Visibility == Visibility.Visible, "Expanded actions changed");
        foreach (var (button, image, icon) in new[]
        {
            (top.ReplyButton, top.replyimage, "_reply"), (top.SendButton, top.sendimage, "_send"),
            (top.EditButton, top.editransimage, "_edit"), (top.SaveButton, top.saveimage, "_save"),
            (top.CancelButton, top.cancelimage, "_cancel"), (top.DeleteButton, top.trashimage, "_trash"),
            (top.AIButton, top.robotimage, "_robot")
        })
        {
            top.ButtonMouseEnter(button, null);
            Source(image, icon + ".color");
            top.ButtonMouseLeave(button, null);
            Source(image, icon);
        }

        top.SetAIProcessed(true);
        Check(top.AIFlag.Visibility == Visibility.Visible && top.AIFlag.Foreground == Brushes.DeepSkyBlue, "Processed AI marker changed");
        top.Editing();
        Check(top.SaveButton.Visibility == Visibility.Visible && top.CancelButton.Visibility == Visibility.Visible && top.LabelButton.Visibility == Visibility.Collapsed, "Editing actions changed");
        top.EndEditing();
        Check(top.SaveButton.Visibility == Visibility.Collapsed && top.CancelButton.Visibility == Visibility.Collapsed && top.LabelButton.Visibility == Visibility.Visible, "End-edit actions changed");

        var timer = (DispatcherTimer)typeof(EmailTop).GetField("_aiFlashTimer", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(top);
        Check(timer.Interval == TimeSpan.FromMilliseconds(500), "AI interval changed");
        for (int request = 0; request < 2; request++)
        {
            top.SetAIBusy(true);
            top.SetAIBusy(true);
            top.ButtonMouseEnter(top.AIButton, null);
            Source(top.robotimage, "_robot");
            Pump(600);
            Source(top.robotimage, "_robot.color");
            top.ButtonMouseLeave(top.AIButton, null);
            Source(top.robotimage, "_robot.color");
            Pump(500);
            Source(top.robotimage, "_robot");
            SetHover(top.AIButton, true);
            top.SetAIBusy(false);
            Source(top.robotimage, "_robot.color");
            Check(!timer.IsEnabled, "AI timer did not stop");
            SetHover(top.AIButton, false);
            top.ButtonMouseLeave(top.AIButton, null);
        }
        top.ViewClick(false);
        top.SetAIBusy(true);
        Pump(600);
        Check(top.AIButton.Visibility == Visibility.Collapsed && top.DeleteButton.Visibility == Visibility.Hidden, "AI timer changed visibility");
        top.RaiseEvent(new RoutedEventArgs(FrameworkElement.UnloadedEvent));
        Check(!timer.IsEnabled, "AI timer survived unload");
        Source(top.robotimage, "_robot");
        Pump(600);
        Source(top.robotimage, "_robot");

        var compose = new EmailTop();
        compose.Compose(null);
        compose.SetAIBusy(true);
        compose.SetAIBusy(false);
        Check(compose.BookButton.Visibility == Visibility.Hidden && compose.SendButton.Visibility == Visibility.Visible && compose.AIButton.Visibility == Visibility.Visible && compose.DeleteButton.Visibility == Visibility.Collapsed, "Compose visibility changed");
        var reply = new EmailTop();
        reply.Compose(new PkeeMail());
        reply.SetAIBusy(true);
        reply.RaiseEvent(new RoutedEventArgs(FrameworkElement.UnloadedEvent));
        Check(reply.SendButton.Visibility == Visibility.Visible && reply.CancelButton.Visibility == Visibility.Visible && reply.AIButton.Visibility == Visibility.Visible, "Reply teardown changed actions");
        return top;
    }

    private static EmailAccount TestAccount()
    {
        var account = new EmailAccount();
        Source(account.trashimage, "_trash");
        Invoke(account, "DeleteAccountMouseEnter", account.DeleteAccountButton, null);
        Source(account.trashimage, "_trash.color");
        Invoke(account, "DeleteAccountMouseLeave", account.DeleteAccountButton, null);
        Source(account.trashimage, "_trash");
        return account;
    }

    private static void Invoke(object target, string method, params object[] args) =>
        target.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).Invoke(target, args);

    private static void SetHover(UIElement element, bool value)
    {
        var writeFlag = typeof(UIElement).GetMethod("WriteFlag", BindingFlags.Instance | BindingFlags.NonPublic);
        var flag = Enum.Parse(writeFlag.GetParameters()[0].ParameterType, "IsMouseOverCache");
        writeFlag.Invoke(element, new[] { flag, (object)value });
        var key = (DependencyPropertyKey)typeof(UIElement).GetField("IsMouseOverPropertyKey", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
        element.SetValue(key, value);
    }

    private static void Pump(int milliseconds)
    {
        var frame = new DispatcherFrame();
        var stop = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(milliseconds) };
        stop.Tick += (_, _) => { stop.Stop(); frame.Continue = false; };
        stop.Start();
        Dispatcher.PushFrame(frame);
    }

    private static void RenderSamples(string directory, MainToolbar toolbar, EmailTop top, EmailAccount account)
    {
        System.IO.Directory.CreateDirectory(directory);
        top._open = true;
        top.ViewClick(true);
        top.BookButton.Visibility = Visibility.Visible;
        top.RefreshBookImage();
        var panel = new StackPanel { Background = Brushes.White, Width = 1400 };
        panel.Children.Add(toolbar);
        panel.Children.Add(top);
        panel.Children.Add(account);
        var icons = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(10) };
        foreach (string name in new[] { "_book.closes", "_book.opens", "_send", "_send.color", "_robot", "_robot.color" })
        {
            icons.Children.Add(new Image { Source = IconImages.Get($"images/{name}.png"), Width = 18, Height = 18, Stretch = Stretch.Uniform, Margin = new Thickness(8), SnapsToDevicePixels = true, UseLayoutRounding = true });
            RenderOptions.SetBitmapScalingMode(icons.Children[^1], BitmapScalingMode.Fant);
        }
        panel.Children.Add(icons);
        panel.Measure(new Size(1400, 500));
        panel.Arrange(new Rect(0, 0, 1400, panel.DesiredSize.Height));
        panel.UpdateLayout();
        foreach (double scale in new[] { 1.0, 1.25, 1.5, 2.0 })
        {
            var bitmap = new RenderTargetBitmap((int)Math.Ceiling(panel.ActualWidth * scale), (int)Math.Ceiling(panel.ActualHeight * scale), 96 * scale, 96 * scale, PixelFormats.Pbgra32);
            bitmap.Render(panel);
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(bitmap));
            using var stream = System.IO.File.Create(System.IO.Path.Combine(directory, $"icons-{scale * 100:0}.png"));
            encoder.Save(stream);
            Check(bitmap.PixelWidth == (int)Math.Ceiling(1400 * scale), "Scaled render dimensions changed");
        }
    }
}
