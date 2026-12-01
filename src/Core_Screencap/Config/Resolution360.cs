using System.ComponentModel;

#pragma warning disable CS1591 // Missing XML comment for publicly visible type or member

namespace Screencap
{
    /// <summary>
    /// Horizontal resolutions available for 360 degree screenshots.
    /// </summary>
    public enum Resolution360Size
    {
        [Description("1024 px")] _1024 = 1024,
        [Description("2048 px")] _2048 = 2048,
        [Description("4096 px")] _4096 = 4096,
        [Description("8192 px")] _8192 = 8192,
    }
}
