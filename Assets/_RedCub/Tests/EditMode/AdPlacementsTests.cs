using System;
using System.Collections.Generic;
using NUnit.Framework;
using RedCub.Application;

namespace RedCub.Tests
{
    public class AdPlacementsTests
    {
        private sealed class Provider : IAdProvider
        {
            public bool MenuBannerReady { get; set; } = true;
            public bool ReplayInterstitialReady { get; set; } = true;
            public bool FailReplay;
            public bool FailBanner;
            public int Hides;
            public readonly List<AdPixelRect> Areas = new List<AdPixelRect>();
            public readonly List<Action> Dismissals = new List<Action>();

            public void ShowMenuBanner(AdPixelRect area)
            {
                Areas.Add(area);
                if (FailBanner) throw new InvalidOperationException();
            }

            public void HideMenuBanner() => Hides++;

            public void ShowReplayInterstitial(Action closedOrFailed)
            {
                Dismissals.Add(closedOrFailed);
                if (FailReplay) throw new InvalidOperationException();
            }
        }

        [Test]
        public void MissingProviderLeavesMenuAndReplayAvailable()
        {
            using var ads = new AdPlacements();
            int starts = 0;
            ads.SetMenuBanner(new AdPixelRect(10, 20, 320, 50));
            for (int i = 0; i < 6; i++) ads.Replay(() => starts++);
            Assert.IsFalse(ads.MenuBannerReady);
            Assert.IsFalse(ads.IsBusy);
            Assert.AreEqual(6, starts);
        }

        [Test]
        public void BannerFollowsLayoutAndFillAndHidesOnDispose()
        {
            var first = new AdPixelRect(12, 16, 390, 50);
            var second = new AdPixelRect(4, 28, 360, 50);
            var provider = new Provider();
            var ads = new AdPlacements(provider);
            ads.SetMenuBanner(first);
            ads.SetMenuBanner(first);
            ads.SetMenuBanner(second);
            CollectionAssert.AreEqual(new[] { first, second }, provider.Areas);
            provider.MenuBannerReady = false;
            ads.SetMenuBanner(second);
            ads.SetMenuBanner(null);
            Assert.AreEqual(1, provider.Hides);
            provider.MenuBannerReady = true;
            ads.SetMenuBanner(first);
            ads.Dispose();
            ads.Dispose();
            ads.SetMenuBanner(first);
            Assert.AreEqual(2, provider.Hides);
            Assert.AreEqual(3, provider.Areas.Count);
            Assert.IsFalse(ads.MenuBannerReady);
        }

        [Test]
        public void FailedBannerReleasesFooterAndDoesNotRetryEveryFrame()
        {
            var provider = new Provider { FailBanner = true };
            using var ads = new AdPlacements(provider);
            var area = new AdPixelRect(0, 0, 320, 50);
            ads.SetMenuBanner(area);
            ads.SetMenuBanner(area);
            Assert.IsFalse(ads.MenuBannerReady);
            Assert.AreEqual(1, provider.Areas.Count);
            Assert.AreEqual(1, provider.Hides);
        }

        [Test]
        public void EveryThirdReplayChecksFillAndDeduplicatesRequests()
        {
            var provider = new Provider { ReplayInterstitialReady = false };
            using var ads = new AdPlacements(provider);
            int starts = 0;
            Action start = () => starts++;
            for (int i = 0; i < 3; i++) ads.Replay(start);
            Assert.AreEqual(3, starts);
            provider.ReplayInterstitialReady = true;
            for (int i = 0; i < 3; i++) ads.Replay(start);
            ads.Replay(start);
            Assert.AreEqual(5, starts);
            Assert.IsTrue(ads.IsBusy);
            Assert.AreEqual(1, provider.Dismissals.Count);
            provider.Dismissals[0]();
            provider.Dismissals[0]();
            ads.Tick(0);
            ads.Tick(0);
            Assert.AreEqual(6, starts);
            Assert.IsFalse(ads.IsBusy);
        }

        [Test]
        public void LostCallbackCannotBlockReplayOrCompleteALaterAd()
        {
            var provider = new Provider();
            using var ads = new AdPlacements(provider);
            int starts = 0;
            Action start = () => starts++;
            for (int i = 0; i < 3; i++) ads.Replay(start);
            ads.Tick(89f);
            Assert.IsTrue(ads.IsBusy);
            ads.Tick(1f);
            Assert.AreEqual(3, starts);
            for (int i = 0; i < 3; i++) ads.Replay(start);
            provider.Dismissals[0]();
            ads.Tick(0);
            Assert.IsTrue(ads.IsBusy);
            Assert.AreEqual(5, starts);
            provider.Dismissals[1]();
            ads.Tick(0);
            Assert.AreEqual(6, starts);
        }

        [Test]
        public void DisplayExceptionAndLateCallbackStartOnlyOneRun()
        {
            var provider = new Provider { FailReplay = true };
            int errors = 0;
            using var ads = new AdPlacements(provider, error => errors++);
            int starts = 0;
            for (int i = 0; i < 3; i++) ads.Replay(() => starts++);
            Assert.IsFalse(ads.IsBusy);
            provider.Dismissals[0]();
            ads.Tick(0);
            Assert.AreEqual(1, errors);
            Assert.AreEqual(3, starts);
        }

        [Test]
        public void DestroyedViewCannotLaunchReplayAfterDismissal()
        {
            var provider = new Provider();
            var ads = new AdPlacements(provider);
            int starts = 0;
            for (int i = 0; i < 3; i++) ads.Replay(() => starts++);
            ads.Dispose();
            provider.Dismissals[0]();
            ads.Tick(100f);
            Assert.AreEqual(2, starts);
            Assert.IsFalse(ads.IsBusy);
        }
    }
}
