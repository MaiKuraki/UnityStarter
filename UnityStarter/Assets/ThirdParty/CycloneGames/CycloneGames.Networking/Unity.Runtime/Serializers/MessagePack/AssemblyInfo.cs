using System;

// UnityLinker treats a PreserveAttribute applied at assembly scope as a link root.
// This attribute controls stripping only; formatter registration comes from generated code.
[assembly: CycloneGames.Networking.Serializer.MessagePack.Preserve]

namespace CycloneGames.Networking.Serializer.MessagePack
{
    [AttributeUsage(AttributeTargets.All, Inherited = false)]
    internal sealed class PreserveAttribute : Attribute
    {
    }
}
