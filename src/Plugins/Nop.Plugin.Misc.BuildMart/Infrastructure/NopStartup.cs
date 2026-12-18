using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Nop.Core.Infrastructure;
using Nop.Plugin.Misc.BuildMart.Services;

namespace Nop.Plugin.Misc.BuildMart.Infrastructure;

public class NopStartup : INopStartup
{
    public void ConfigureServices(IServiceCollection services, IConfiguration configuration)
    {
        services.AddScoped<CatalogSeeder>();
        services.AddScoped<ProductKnowledge>();
        services.AddScoped<OllamaChatService>();
    }

    public void Configure(IApplicationBuilder application)
    {
    }

    public int Order => 0;
}
