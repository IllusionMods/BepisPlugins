using System;
using System.ComponentModel;
using System.Linq;
using UnityEngine;

#pragma warning disable CS1591 // Missing XML comment for publicly visible type or member

namespace Screencap
{
    /// <summary>  
    /// Different types of transparency used in screenshots.
    /// </summary>  
    public enum AlphaMode
    {
        [Description("No transparency")]
        None = 0,
#if HS2 || AI
        [Description("Composite")]
        composite = 1
#else
        [Description("Cutout transparency (hard edges)")]
        blackout = 1,
        [Description("Gradual transparency (has issues with some effects)")]
        rgAlpha = 2,
#endif
    }

    internal static class AlphaModeUtils
    {
        private static GUIContent GetContent(this AlphaMode mode)
        {
            switch (mode)
            {
                case AlphaMode.None: return new GUIContent("No", "Keep opaque background");
#if HS2 || AI
                case AlphaMode.composite: return new GUIContent("Composite", "Gradual transparency");
#else
                case AlphaMode.blackout: return new GUIContent("Cutout", "Hard edge cut out");
                case AlphaMode.rgAlpha: return new GUIContent("Gradual", "Gradual transparency");
#endif
                default: return new GUIContent(mode.ToString());
            }
        }

        public static readonly AlphaMode Default =
#if HS2 || AI
            AlphaMode.composite;
#else
            AlphaMode.rgAlpha;
#endif

        public static readonly GUIContent[] AllModes = Enum.GetValues(typeof(AlphaMode)).Cast<AlphaMode>().OrderBy(x => (int)x).Select(GetContent).ToArray();
    }
}
