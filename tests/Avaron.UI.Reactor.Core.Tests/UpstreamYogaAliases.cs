global using YogaBoxSizing = Avaron.UI.Reactor.Layout.YogaBoxSizing;
global using YogaConfig = Avaron.UI.Reactor.Layout.YogaConfig;
global using YogaDisplay = Avaron.UI.Reactor.Layout.YogaDisplay;
global using YogaEdge = Avaron.UI.Reactor.Layout.YogaEdge;
global using YogaGutter = Avaron.UI.Reactor.Layout.YogaGutter;
global using YogaMeasureMode = Avaron.UI.Reactor.Layout.YogaMeasureMode;
global using YogaNode = Avaron.UI.Reactor.Layout.YogaNode;
global using YogaOverflow = Avaron.UI.Reactor.Layout.YogaOverflow;
global using YogaSize = Avaron.UI.Reactor.Layout.YogaSize;
global using YogaUnit = Avaron.UI.Reactor.Layout.YogaUnit;
global using YogaValue = Avaron.UI.Reactor.Layout.YogaValue;
global using FlexAlign = Avaron.UI.Reactor.Layout.FlexAlign;
global using FlexDirection = Avaron.UI.Reactor.Layout.FlexDirection;
global using FlexJustify = Avaron.UI.Reactor.Layout.FlexJustify;
global using FlexLayoutDirection = Avaron.UI.Reactor.Layout.FlexLayoutDirection;
global using FlexPositionType = Avaron.UI.Reactor.Layout.FlexPositionType;
global using FlexWrap = Avaron.UI.Reactor.Layout.FlexWrap;

namespace Microsoft.UI.Reactor.Layout
{
}

namespace Xunit
{
    [AttributeUsage(AttributeTargets.Method)]
    public sealed class FactAttribute : Attribute
    {
    }

    public static class Assert
    {
        public static void Equal<T>(T expected, T actual)
        {
            if (!EqualityComparer<T>.Default.Equals(expected, actual))
            {
                throw new InvalidOperationException($"Assert.Equal failed. Expected '{expected}', actual '{actual}'.");
            }
        }
    }
}
