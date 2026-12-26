namespace CycloneGames.UIFramework.Runtime
{
    public enum ChildClosePolicy
    {
        Reparent,

        Cascade,

        Detach,
    }

    public readonly struct UINavigationEntry
    {
        public string WindowId { get; }
        public string OpenerId { get; }
        public object Context { get; }
        public long Sequence { get; }

        public UINavigationEntry(string windowId, string openerId, object context, long sequence)
        {
            WindowId = windowId;
            OpenerId = openerId;
            Context = context;
            Sequence = sequence;
        }

        public override string ToString()
        {
            return $"{OpenerId ?? "ROOT"} -> {WindowId} ({Sequence})";
        }
    }
}
