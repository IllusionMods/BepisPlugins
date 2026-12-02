using System.ComponentModel;
using UnityEngine;

#pragma warning disable CS1591 // Missing XML comment for publicly visible type or member

namespace Screencap
{
    /// <summary>  
    /// Different types of transparency used in screenshots.
    /// </summary>  
    public enum AntialiasingMode
    {
        [Description("No antialiasing")] None = 0,

        [Description("Supersampling 2x")] SuperSamplingX2 = 2,
        [Description("Supersampling 3x")] SuperSamplingX3 = 3,
        [Description("Supersampling 4x")] SuperSamplingX4 = 4,

        [Description("Multisampling Low")] MultiSamplingLow = 10,
        [Description("Multisampling Medium")] MultiSamplingMedium = 11,
        [Description("Multisampling High")] MultiSamplingHigh = 12,

        Default = SuperSamplingX2,
    }

    internal static class AntialiasingModeUtils
    {
        public static readonly AntialiasingMode[] AllModes =
        {
            AntialiasingMode.None,
            AntialiasingMode.SuperSamplingX2,
            AntialiasingMode.SuperSamplingX3,
            AntialiasingMode.SuperSamplingX4,
            AntialiasingMode.MultiSamplingLow,
            AntialiasingMode.MultiSamplingMedium,
            AntialiasingMode.MultiSamplingHigh,
        };

        public static int GetDownscalingRate(this AntialiasingMode mode)
        {
            switch (mode)
            {
                case AntialiasingMode.SuperSamplingX2: return 2;
                case AntialiasingMode.SuperSamplingX3: return 3;
                case AntialiasingMode.SuperSamplingX4: return 4;
                default: return 1;
            }
        }

        public static int GetMultisamplingGridSize(this AntialiasingMode mode)
        {
            switch (mode)
            {
                case AntialiasingMode.MultiSamplingLow: return 3;
                case AntialiasingMode.MultiSamplingMedium: return 5;
                case AntialiasingMode.MultiSamplingHigh: return 10;
                default: return 1;
            }
        }

        public static AntialiasingMode FromDownscalingRate(int rate)
        {
            switch (rate)
            {
                case 2: return AntialiasingMode.SuperSamplingX2;
                case 3: return AntialiasingMode.SuperSamplingX3;
                case 4: return AntialiasingMode.SuperSamplingX4;
                default: return AntialiasingMode.None;
            }
        }

        public static GUIContent GetContent(this AntialiasingMode mode)
        {
            switch (mode)
            {
                case AntialiasingMode.None: return new GUIContent("Off", "Game's own AA is left on");
                case AntialiasingMode.SuperSamplingX2: return new GUIContent("2x", "Supersampling 2x");
                case AntialiasingMode.SuperSamplingX3: return new GUIContent("3x", "Supersampling 3x");
                case AntialiasingMode.SuperSamplingX4: return new GUIContent("4x", "Supersampling 4x");
                case AntialiasingMode.MultiSamplingLow: return new GUIContent("MS Low", "Multisampling low sample count");
                case AntialiasingMode.MultiSamplingMedium: return new GUIContent("MS Med", "Multisampling optimal sample count");
                case AntialiasingMode.MultiSamplingHigh: return new GUIContent("MS High", "Multisampling high sample count");
                default: return new GUIContent(mode.ToString());
            }
        }
    }
}
