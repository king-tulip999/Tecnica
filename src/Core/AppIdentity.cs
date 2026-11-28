using System.IO;

namespace Core;

public enum AppKind { Tecnica, Velocita, Cromatica }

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

    public static T Pick<T>(T tecnica, T velocita, T cromatica) => Kind switch
    {
        AppKind.Tecnica => tecnica,
        AppKind.Cromatica => cromatica,
        _ => velocita,
    };

    public static string Name => Pick("Tecnica", "Velocita", "Cromatica");

    public static bool DevBuild { get; } = File.Exists(Path.Combine(AppContext.BaseDirectory, "Core.dll"));

    public static string ReleaseDataName => SimHub ? "Velocita SimHub" : Name;

    public static string DataName => DevBuild && !SimHub ? Name + " Dev" : ReleaseDataName;

    public static string ExeName => Name + ".exe";

    public const string SimHubExe = "VelocitaSimHub.exe";

    public static bool IsTecnica => Kind == AppKind.Tecnica;

    public static bool IsVelocita => Kind == AppKind.Velocita;

    public static bool IsCromatica => Kind == AppKind.Cromatica;

    public static bool NeedsAdmin => IsTecnica;

    public const string OldDataFolder = "Pit-Box";
}
