using Microsoft.Extensions.DependencyInjection;
using Siteswaps.Generator.Components.State;
using Siteswaps.Generator.Services;
using Siteswaps.Jif.Components.Navigation;
using Siteswaps.Jif.Components.Storage;

namespace Siteswaps.Generator;

public static class DependencyInjectionExtensions
{
    public static void InstallGenerator(this IServiceCollection services)
    {
        services.AddScoped<INavigation, NavigationManagerAdapter>();
        services.AddScoped<UrlStateNavigation>();

        services.AddScoped<IBrowserLocalStorage, BrowserLocalStorage>();
        services.AddSingleton<AppUpdateService>();
    }
}
