using System.Reflection;
using System.Runtime.Loader;

namespace Vsd2Vsdx.Core.Conversion;

/// <summary>
/// Loads optional providers from <c>plugins/&lt;Name&gt;/&lt;Name&gt;.dll</c>.
/// This is how closed-source engines (e.g. an Aspose plugin the user licenses
/// themselves) are added without the open-source core ever depending on them.
/// </summary>
public static class PluginLoader
{
    public sealed record LoadReport(IReadOnlyList<IConversionProvider> Providers, IReadOnlyList<string> Errors);

    public static LoadReport LoadFrom(string pluginsDirectory)
    {
        var providers = new List<IConversionProvider>();
        var errors = new List<string>();
        if (!Directory.Exists(pluginsDirectory))
            return new LoadReport(providers, errors);

        foreach (var dir in Directory.EnumerateDirectories(pluginsDirectory))
        {
            var dll = Path.Combine(dir, Path.GetFileName(dir) + ".dll");
            if (!File.Exists(dll))
                continue;
            try
            {
                var context = new PluginLoadContext(dll);
                var assembly = context.LoadFromAssemblyPath(Path.GetFullPath(dll));
                foreach (var type in assembly.GetExportedTypes())
                {
                    if (type.IsAbstract || !typeof(IConversionProvider).IsAssignableFrom(type))
                        continue;
                    if (type.GetConstructor(Type.EmptyTypes) is null)
                    {
                        errors.Add($"{type.FullName} in {dll}: needs a public parameterless constructor.");
                        continue;
                    }
                    providers.Add((IConversionProvider)Activator.CreateInstance(type)!);
                }
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                // A broken plugin must never prevent the app from starting.
                errors.Add($"{dll}: {ex.GetBaseException().Message}");
            }
        }

        return new LoadReport(providers, errors);
    }

    /// <summary>
    /// Resolves the plugin's own dependencies from its folder, but shares Vsd2Vsdx.Core
    /// with the host so the IConversionProvider type identity matches.
    /// </summary>
    private sealed class PluginLoadContext(string pluginPath) : AssemblyLoadContext(isCollectible: false)
    {
        private readonly AssemblyDependencyResolver _resolver = new(pluginPath);

        protected override Assembly? Load(AssemblyName name)
        {
            if (name.Name == typeof(IConversionProvider).Assembly.GetName().Name)
                return null;
            var path = _resolver.ResolveAssemblyToPath(name);
            return path is null ? null : LoadFromAssemblyPath(path);
        }

        protected override IntPtr LoadUnmanagedDll(string unmanagedDllName)
        {
            var path = _resolver.ResolveUnmanagedDllToPath(unmanagedDllName);
            return path is null ? IntPtr.Zero : LoadUnmanagedDllFromPath(path);
        }
    }
}
