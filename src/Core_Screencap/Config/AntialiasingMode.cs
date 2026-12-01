using System;
using System.ComponentModel;
using System.Linq;

#pragma warning disable CS1591 // Missing XML comment for publicly visible type or member

namespace Screencap
{
    /// <summary>  
    /// Different types of transparency used in screenshots.
    /// </summary>  
    public enum AntialiasingMode
    {
        [Description("No antialiasing")]
        None = 0,
        Default = 1,
        SuperSamplingX2 = 1,
        SuperSamplingX3 = 2,
        SuperSamplingX4 = 3,
        MultiSamplingLow = 10,
        MultiSamplingMedium = 11,
        MultiSamplingHigh = 12,
    }

//    internal static class AntialiasingModeUtils
//    {
//        private static string GetDisplayName(this AlphaMode mode)
//        {
//            switch (mode)
//            {
//                case AlphaMode.None:
//                    return "No";
//#if HS2 || AI
//                    case AlphaMode.composite:
//                        return "Composite";
//#else
//                case AlphaMode.blackout:
//                    return "Cutout";
//                case AlphaMode.rgAlpha:
//                    return "Gradual";
//#endif
//                default:
//                    return null;
//            }
//            ;
//        }
//
//        public static readonly AlphaMode Default =
//#if HS2 || AI
//                AlphaMode.composite;
//#else
//            AlphaMode.rgAlpha;
//#endif
//
//        public static readonly string[] AllModes = Enum.GetValues(typeof(AlphaMode)).Cast<AlphaMode>().OrderBy(x => (int)x).Select(x => x.GetDisplayName()).ToArray();
//    }
}
