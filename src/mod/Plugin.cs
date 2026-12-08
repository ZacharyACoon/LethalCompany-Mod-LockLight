using BepInEx;

namespace LockLight
{
    /// <summary>
    /// BepInEx entry point.
    /// Marked vanilla-compatible (AssemblyMetadata in LockLight.csproj), so the Vanilla Compatible mod
    /// keeps hosted lobbies labeled unmodded when every loaded mod is vanilla-compatible.
    /// </summary>
    [BepInPlugin(Mod.Guid, Mod.Name, ModVersion.Numeric)] // BepInEx needs plain X.Y.Z
    [BepInDependency("zacharyacoon.vanillacompatible")]
    public class Plugin : BaseUnityPlugin
    {
        private void Awake()
        {
            var log = Logger;
            Mod.Log = new ModLogger((level, message) =>
            {
                switch (level)
                {
                    case "Error": log.LogError(message); break;
                    case "Warning": log.LogWarning(message); break;
                    default: log.LogInfo(message); break;
                }
            });

            Mod.Init();
        }
    }
}
