internal sealed class AchievementSession26
{
    object syncedNetwork;
    internal void Attach(object network) { syncedNetwork=network; }
    internal bool Applies(object network,bool enabled,bool ready,bool replica,bool connected,bool playing)
    {
        return enabled && ready && replica && connected && playing &&
            network!=null && object.ReferenceEquals(network,syncedNetwork);
    }
}
