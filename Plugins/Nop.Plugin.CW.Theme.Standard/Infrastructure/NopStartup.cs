using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Nop.Core.Infrastructure;
using Nop.Plugin.CW.Theme.Standard.StoreSeeds.EvolutionSafety;

namespace Nop.Plugin.CW.Theme.Standard.Infrastructure;

public class NopStartup : INopStartup
{
    public void ConfigureServices(IServiceCollection services, IConfiguration configuration)
    {
        services.AddScoped<IEvolutionSafetySeed, EvolutionSafetySeed>();
    }

    public void Configure(IApplicationBuilder application)
    {
    }

    //after nop and CW.ThemeCore, whose services the seed uses
    public int Order => 3001;
}
