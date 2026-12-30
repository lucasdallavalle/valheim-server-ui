using BepInEx.Configuration;
using ConditionalConfigSync;
using HarmonyLib;

public sealed partial class MundoCraftSync
{
    readonly AchievementSession26 achievements=new AchievementSession26();
    ConfigEntry<bool> allowAchievements;

    void InstallAchievements()
    {
        allowAchievements=Config.Bind("Server","AllowSteamAchievements",false,
            "Permitir conquistas da Steam nesta sessão. Desligado mantém as regras do jogo e a preferência individual.");
        sync.AddConfigEntry(allowAchievements,ConfigSyncMode.AlwaysServerControlled);
        sync.InitialSyncCompleted+=AttachAchievementSession;
        sync.ServerConnectionReset+=ClearAchievementSession;
        allowAchievements.SettingChanged+=delegate { ReportAchievements(); };
        ReportAchievements();
    }

    void ReportAchievements()
    {
        Logger.LogInfo("AllowSteamAchievements="+allowAchievements.Value+" synced="+sync.InitialSyncDone);
    }

    void ClearAchievementSession() { achievements.Attach(null); }

    void AttachAchievementSession()
    {
        // Initial config can arrive before GetServerRPC becomes ready. Bind to this ZNet lifetime.
        var net=ZNet.instance;
        achievements.Attach(net && !net.IsServer() && !sync.IsSourceOfTruth ? net : null);
        ReportAchievements();
    }

    static bool SessionAllowsAchievements()
    {
        var mod=cinema;
        var net=ZNet.instance;
        if (!mod || !net || net.IsServer() || !mod.allowAchievements.Value) return false;
        var peer=net.GetServerRPC();
        return mod.achievements.Applies(net,mod.allowAchievements.Value,mod.sync.InitialSyncDone,
            !mod.sync.IsSourceOfTruth,peer!=null && peer.IsConnected(),Player.m_localPlayer);
    }

    // Preserve native success and difficulty requirements. Never set character keys
    // or change the shared cheat check used by crafting, drops and world generation.
    [HarmonyPatch(typeof(Achievements),"CanGetAchievements",new System.Type[] {typeof(bool)})]
    static class AchievementEligibility
    {
        static void Postfix(ref bool __result)
        {
            if (!__result && SessionAllowsAchievements()) __result=true;
        }
    }

    // Vanilla builds this label independently from CanGetAchievements.
    [HarmonyPatch(typeof(InventoryGui),"UpdateAchievementsList")]
    static class AchievementStatus
    {
        static void Postfix(object ___m_achievementsCheatedText)
        {
            if (!SessionAllowsAchievements() || !(___m_achievementsCheatedText as UnityEngine.Object)) return;
            var text=___m_achievementsCheatedText.GetType().GetProperty("text");
            if (text!=null && text.CanWrite)
                text.SetValue(___m_achievementsCheatedText,"Conquistas permitidas nesta sessão pelo servidor.",null);
        }
    }
}
