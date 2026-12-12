using System;

namespace RedCub.Application
{
    /// <summary>Called from the game thread. Native callbacks only signal their own request.</summary>
    public sealed class AdPlacements : IDisposable
    {
        private const int ReplaysPerInterstitial = 3;
        private const float MaxWaitSeconds = 90f;

        private sealed class CloseSignal
        {
            public volatile bool Received;
            public void Close() => Received = true;
        }

        private readonly IAdProvider provider;
        private readonly Action<Exception> reportError;
        private AdPixelRect? visibleBanner;
        private bool bannerFaulted;
        private bool disposed;
        private int replayCount;
        private Action pendingReplay;
        private CloseSignal signal;
        private float waitSeconds;

        public AdPlacements(IAdProvider provider = null, Action<Exception> reportError = null)
        {
            this.provider = provider;
            this.reportError = reportError;
        }

        public bool IsBusy => pendingReplay != null;

        public bool MenuBannerReady
        {
            get
            {
                if (disposed || provider == null || bannerFaulted)
                    return false;

                try
                {
                    return provider.MenuBannerReady;
                }
                catch (Exception error)
                {
                    bannerFaulted = true;
                    reportError?.Invoke(error);
                    return false;
                }
            }
        }

        public void SetMenuBanner(AdPixelRect? area)
        {
            if (disposed) return;

            if (area.HasValue && (area.Value.Width <= 0 || area.Value.Height <= 0 || !MenuBannerReady))
                area = null;
            if (Nullable.Equals(visibleBanner, area)) return;

            if (!area.HasValue)
            {
                HideBanner();
                return;
            }

            visibleBanner = area;
            try
            {
                provider.ShowMenuBanner(area.Value);
            }
            catch (Exception error)
            {
                bannerFaulted = true;
                HideBanner();
                reportError?.Invoke(error);
            }
        }

        private void HideBanner()
        {
            visibleBanner = null;
            try
            {
                provider.HideMenuBanner();
            }
            catch (Exception error)
            {
                reportError?.Invoke(error);
            }
        }

        public void Replay(Action startRun)
        {
            if (startRun == null) throw new ArgumentNullException(nameof(startRun));
            if (disposed || IsBusy) return;

            replayCount++;
            if (replayCount == ReplaysPerInterstitial)
            {
                replayCount = 0;
                try
                {
                    if (provider != null && provider.ReplayInterstitialReady)
                    {
                        signal = new CloseSignal();
                        pendingReplay = startRun;
                        waitSeconds = 0;
                        provider.ShowReplayInterstitial(signal.Close);
                        return;
                    }
                }
                catch (Exception error)
                {
                    pendingReplay = null;
                    signal = null;
                    reportError?.Invoke(error);
                }
            }
            startRun();
        }

        public void Tick(float unscaledDeltaTime)
        {
            if (!IsBusy) return;
            waitSeconds += unscaledDeltaTime;
            if (!signal.Received && waitSeconds < MaxWaitSeconds) return;

            Action startRun = pendingReplay;
            pendingReplay = null;
            signal = null;
            startRun();
        }

        public void Dispose()
        {
            if (disposed) return;
            SetMenuBanner(null);
            disposed = true;
            pendingReplay = null;
            signal = null;
        }
    }
}
