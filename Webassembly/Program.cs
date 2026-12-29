using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using Microsoft.JSInterop;
using Siteswaps.Generator;
using Siteswaps.Generator.Components;
using VisNetwork.Blazor;

namespace Webassembly;

public class Program
{
    [DynamicDependency(
        DynamicallyAccessedMemberTypes.All,
        typeof(Siteswaps.Generator.Components.WizardPage.WizardPage)
    )]
    [DynamicDependency(
        DynamicallyAccessedMemberTypes.All,
        typeof(Siteswaps.Generator.Components.Settings)
    )]
    [DynamicDependency(
        DynamicallyAccessedMemberTypes.All,
        typeof(Siteswaps.Generator.Components.SiteswapLab.SiteswapLabPage)
    )]
    [DynamicDependency(
        DynamicallyAccessedMemberTypes.All,
        typeof(Siteswaps.Generator.Components.Feeding.FeedingPage)
    )]
    [DynamicDependency(
        DynamicallyAccessedMemberTypes.All,
        typeof(Siteswaps.Components.CausalDiagram.CausalDiagramEditor)
    )]
    [DynamicDependency(
        DynamicallyAccessedMemberTypes.All,
        typeof(Siteswaps.Components.Details.DetailPage)
    )]
    [DynamicDependency(
        DynamicallyAccessedMemberTypes.All,
        typeof(Siteswaps.Components.Diagram.TransitionGraphView)
    )]
    [DynamicDependency(
        DynamicallyAccessedMemberTypes.All,
        typeof(Siteswaps.Components.Diagram.StateGraphEditor)
    )]
    [DynamicDependency(
        DynamicallyAccessedMemberTypes.All,
        typeof(Webassembly.Components.DesignTests.TestPage)
    )]
    public static async Task Main(string[] args)
    {
        var builder = WebAssemblyHostBuilder.CreateDefault(args);
        builder.RootComponents.Add<App>("#app");
        builder.RootComponents.Add<HeadOutlet>("head::after");

        builder.Services.InstallGenerator();
        builder.Services.AddLocalization();
        builder.Services.AddVisNetwork();

        var host = builder.Build();

        var js = host.Services.GetRequiredService<IJSRuntime>();
        var cultureName = AppCultures.Normalize(
            await js.InvokeAsync<string>("blazorCulture.getPreferred")
        );
        var culture = new CultureInfo(cultureName);
        CultureInfo.DefaultThreadCurrentCulture = culture;
        CultureInfo.DefaultThreadCurrentUICulture = culture;
        await js.InvokeVoidAsync("blazorCulture.setDocumentLang", cultureName);

        await host.RunAsync();
    }
}
