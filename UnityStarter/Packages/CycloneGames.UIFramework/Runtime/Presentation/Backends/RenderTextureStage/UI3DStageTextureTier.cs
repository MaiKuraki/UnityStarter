using System;
using UnityEngine;

namespace CycloneGames.UIFramework.Presentation
{
    [Serializable]
    public struct UI3DStageTextureTier : IEquatable<UI3DStageTextureTier>
    {
        public int width;
        public int height;
        public int depth;

        public UI3DStageTextureTier(int width, int height, int depth)
        {
            this.width = width;
            this.height = height;
            this.depth = depth;
        }

        public bool Equals(UI3DStageTextureTier other)
        {
            return width == other.width
                && height == other.height
                && depth == other.depth;
        }

        public override bool Equals(object obj)
        {
            return obj is UI3DStageTextureTier other && Equals(other);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                int hash = width;
                hash = (hash * 397) ^ height;
                hash = (hash * 397) ^ depth;
                return hash;
            }
        }
    }
}
