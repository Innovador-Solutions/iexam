using System.Reflection;

namespace iExam.Infrastructure.Persistence;

/// <summary>
/// Modules register the assembly holding their <c>IEntityTypeConfiguration</c> classes here. The single
/// <see cref="AppDbContext"/> applies all of them, giving schema-per-module separation without cross-context
/// transaction coordination. Used identically at runtime and design time (migrations).
/// </summary>
public static class ModelRegistry
{
    private static readonly HashSet<Assembly> Assemblies = [];
    private static readonly Lock Gate = new();

    public static void Register(Assembly assembly)
    {
        lock (Gate)
        {
            Assemblies.Add(assembly);
        }
    }

    public static IReadOnlyCollection<Assembly> All
    {
        get
        {
            lock (Gate)
            {
                return Assemblies.ToArray();
            }
        }
    }
}
