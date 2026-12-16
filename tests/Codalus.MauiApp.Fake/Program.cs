using System.Collections.ObjectModel;
using Avalonia;
using Avalonia.Controls.Maui.Platform;
using Avalonia.Headless;
using Avalonia.Themes.Fluent;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Controls.Hosting;
using Microsoft.Maui.Controls.Xaml;
using Microsoft.Maui.Hosting;
using MauiApplication = Microsoft.Maui.Controls.Application;
using MauiWindow = Microsoft.Maui.Controls.Window;

namespace Contoso.Fake;

/// <summary>
/// A MAUI app on Avalonia's headless platform: one window with <see cref="TodoPage"/>. The live agent's tests start it
/// with the agent as its startup hook; it runs until they end it.
/// </summary>
public static class Program
{
    public static int Main(string[] args)
    {
        AppBuilder.Configure<HostApplication>()
            .UseSkia()
            .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false })
            .StartWithClassicDesktopLifetime(args);
        return 0;
    }
}

/// <summary>Avalonia's side: Fluent and the MAUI backend's control styles, then the MAUI app.</summary>
public sealed class HostApplication : MauiAvaloniaApplication
{
    public override void Initialize()
    {
        Styles.Add(new FluentTheme());
        Styles.Add(new Avalonia.Markup.Xaml.Styling.StyleInclude(new Uri("avares://Avalonia.Controls.Maui/"))
        {
            Source = new Uri("avares://Avalonia.Controls.Maui/Styles/Controls.axaml"),
        });
    }

    protected override MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder();
        builder.UseMauiApp<App>().UseAvaloniaApp();
        return builder.Build();
    }
}

public sealed class App : MauiApplication
{
    protected override MauiWindow CreateWindow(Microsoft.Maui.IActivationState? activationState) =>
        new(new TodoPage()) { Title = "Contoso To-do" };
}

public sealed class TodoItem(string title)
{
    public string Title { get; } = title;
}

public sealed class TodoModel
{
    public string Heading { get; } = "To-do";

    public ObservableCollection<TodoItem> Items { get; } = [new("Milk"), new("Bread")];
}

/// <summary>
/// A page as a Debug build has it: its XAML inflated at run time by MAUI's loader, its class marked with its file by
/// MAUI's XAML generator, its <c>x:Name</c> fields set from the loaded elements.
/// </summary>
[XamlFilePath("TodoPage.xaml")]
public partial class TodoPage : ContentPage
{
    /// <summary>The page's XAML, beside the app (the tests reload changed copies of it).</summary>
    public static string Xaml => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "TodoPage.xaml"));

#pragma warning disable IDE0044 // As MAUI's XAML generator writes it: a reload sets it.
    private Button? AddButton;
#pragma warning restore IDE0044

    public TodoPage()
    {
        this.LoadFromXaml(Xaml);
        AddButton = this.FindByName<Button>(nameof(AddButton));
        BindingContext = new TodoModel();
    }

    /// <summary>The button the page's <c>x:Name</c> field points at now (a reload sets it to the new one).</summary>
    public Button? CurrentAddButton => AddButton;
}
