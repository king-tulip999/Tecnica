using System.IO;

namespace Core;

public enum AppKind { Tecnica, Velocita, Graphica }

public static class AppIdentity
{
    public static AppKind Kind { get; private set; } = AppKind.Tecnica;

    public static bool SimHub { get; private set; }

    public static void Use(AppKind kind) => Kind = kind;

    public static void UseSimHub()
    {
        Kind = AppKind.Velocita;
        SimHub = true;
    }

    public static T Pick<T>(T tecnica, T velocita, T graphica) => Kind switch
    {
        AppKind.Tecnica => tecnica,
        AppKind.Graphica => graphica,
        _ => velocita,
    };

    public static string Name => Pick("Tecnica", "Velocita", "Graphica");

    public static bool DevBuild { get; } = File.Exists(Path.Combine(AppContext.BaseDirectory, "Core.dll"));

    public static string ReleaseDataName => SimHub ? "Velocita SimHub" : Name;

    public static string DataName => DevBuild && !SimHub ? Name + " Dev" : ReleaseDataName;

    public static string ExeName => Name + ".exe";

    public const string SimHubExe = "VelocitaSimHub.exe";

    public static bool IsTecnica => Kind == AppKind.Tecnica;

    public static bool IsVelocita => Kind == AppKind.Velocita;

    public static bool IsGraphica => Kind == AppKind.Graphica;

    public static bool NeedsAdmin => IsTecnica;

    public const string OldDataFolder = "Pit-Box";
}
