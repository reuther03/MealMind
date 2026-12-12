using System.Reflection;
using MealMind.Shared.Abstractions.Modules;

namespace MealMind.Bootstrapper;

public static class ModuleLoader
{
    public static IList<Assembly> LoadAssemblies(IServiceCollection services, IConfiguration configuration)
    {
        const string modulesPath = "MealMind.Modules.";
        const string servicesPath = "MealMind.Services.";

        var assemblies = AppDomain.CurrentDomain.GetAssemblies().ToList();
        var location = assemblies.Where(x => !x.IsDynamic).Select(x => x.Location).ToArray();
        var files = Directory.GetFiles(AppDomain.CurrentDomain.BaseDirectory, "*.dll")
            .Where(x => !location.Contains(x, StringComparer.InvariantCultureIgnoreCase))
            .ToList();

        var disabledModules = new List<string>();
        foreach (var file in files)
        {
            var fileName = Path.GetFileName(file);

            // Modules/services are enabled by default; set e.g. "nutrition:module:enabled": false to disable one.
            var enabled = true;
            if (fileName.StartsWith(modulesPath, StringComparison.OrdinalIgnoreCase))
            {
                var moduleName = fileName[modulesPath.Length..].Split('.')[0];
                enabled = configuration.GetValue($"{moduleName}:module:enabled", true);
            }
            else if (fileName.StartsWith(servicesPath, StringComparison.OrdinalIgnoreCase))
            {
                var servicesName = fileName[servicesPath.Length..].Split('.')[0];
                enabled = configuration.GetValue($"{servicesName}:services:enabled", true);
            }

            if (!enabled)
            {
                disabledModules.Add(file);
            }
        }

        foreach (var disabledModule in disabledModules)
        {
            files.Remove(disabledModule);
        }

        files.ForEach(x => assemblies.Add(AppDomain.CurrentDomain.Load(AssemblyName.GetAssemblyName(x))));

        return assemblies;
    }

    public static IList<IModule> LoadModules(IEnumerable<Assembly> assemblies) =>
        assemblies
            .SelectMany(x => x.GetTypes())
            .Where(x => typeof(IModule).IsAssignableFrom(x) && !x.IsInterface)
            .OrderBy(x => x.Name)
            .Select(Activator.CreateInstance)
            .Cast<IModule>()
            .ToList();
}