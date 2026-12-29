using System.Reflection;
using System.Runtime.Loader;

// Use the local assemblies in place. No game files are copied into the build.
string managed = Assembly.GetExecutingAssembly().GetCustomAttributes<AssemblyMetadataAttribute>()
    .Single(a => a.Key == "Managed").Value!;
AssemblyLoadContext.Default.Resolving += (loader, name) =>
{
    var path = Path.GetFullPath(Path.Combine(managed, name.Name + ".dll"));
    return File.Exists(path) ? loader.LoadFromAssemblyPath(path) : null;
};
BuildBills.Tests.Checks.Run(managed);
