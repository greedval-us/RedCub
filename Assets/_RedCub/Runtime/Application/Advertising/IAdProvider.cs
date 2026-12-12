using System;

namespace RedCub.Application
{
    /// <summary>A screen-space rectangle in physical pixels, measured from the bottom left.</summary>
    public readonly struct AdPixelRect
    {
        public readonly int X;
        public readonly int Y;
        public readonly int Width;
        public readonly int Height;

        public AdPixelRect(int x, int y, int width, int height)
        {
            X = x;
            Y = y;
            Width = width;
            Height = height;
        }
    }

    public interface IAdProvider
    {
        // Readiness is polled by the menu. Return cached availability, including while visible.
        bool MenuBannerReady { get; }
        bool ReplayInterstitialReady { get; }

        // Show or reposition a single banner inside the supplied rectangle.
        void ShowMenuBanner(AdPixelRect area);
        void HideMenuBanner();

        // Notify on dismissal or display failure. The callback may run on a native SDK thread.
        void ShowReplayInterstitial(Action closedOrFailed);
    }
}
