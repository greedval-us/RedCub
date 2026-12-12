#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using RedCub.Application;
using RedCub.Domain;
using RedCub.Infrastructure;
using RedCub.Presentation;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace RedCub.Tests
{
    public class AdPlacementScreensTests
    {
        private sealed class Options : IUserOptions
        {
            public bool Sound { get; set; }
            public bool ReducedMotion { get; set; } = true;
            public string LastMode { get; set; } = FreeModes.Flow;
            public bool HasSeen(string key) => true;
            public void MarkSeen(string key) { }
            public event Action Changed { add { } remove { } }
        }

        private sealed class Provider : IAdProvider
        {
            public bool MenuBannerReady { get; set; }
            public bool ReplayInterstitialReady => true;
            public AdPixelRect? Area;
            public Action Dismiss;
            public int FullscreenShows;

            public void ShowMenuBanner(AdPixelRect area) => Area = area;
            public void HideMenuBanner() => Area = null;
            public void ShowReplayInterstitial(Action closedOrFailed)
            {
                FullscreenShows++;
                Dismiss = closedOrFailed;
            }
        }

        private EndlessView view;
        private Provider provider;
        private ITextCatalog catalog;
        private SessionFileStore store;
        private string directory;
        private string preferenceKey;

        [UnitySetUp]
        public IEnumerator OpenMenu()
        {
            directory = Path.Combine(Path.GetTempPath(), "redcub-ad-ui-" + Guid.NewGuid().ToString("N"));
            preferenceKey = "redcub.qa.language." + Guid.NewGuid().ToString("N");
            store = new SessionFileStore(directory);
            provider = new Provider();
            catalog = AssetDatabase.LoadAssetAtPath<LocalizationResources>(
                "Assets/_RedCub/Localization/LocalizationResources.asset").CreateCatalog(preferenceKey);
            view = new GameObject("Ad placement screen test").AddComponent<EndlessView>();
            view.theme = AssetDatabase.LoadAssetAtPath<VisualTheme>("Assets/_RedCub/Configs/EndlessTheme.asset");
            view.Initialize(catalog, new Options(), store, () => 492, new AdPlacements(provider));
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator CloseMenu()
        {
            UnityEngine.Object.Destroy(view.gameObject);
            yield return null;
            PlayerPrefs.DeleteKey(preferenceKey);
            Directory.Delete(directory, true);
        }

        [UnityTest]
        public IEnumerator BackgroundHidesBannerUntilMenuReturns()
        {
            provider.MenuBannerReady = true;
            view.Rebuild();
            Assert.IsTrue(provider.Area.HasValue);
            view.SendMessage("OnApplicationPause", true);
            catalog.Select(LanguageChoice.English);
            yield return null;
            Assert.IsFalse(provider.Area.HasValue);
            Assert.IsFalse(HasMenuSlot());
            view.SendMessage("OnApplicationPause", false);
            yield return null;
            Assert.IsTrue(provider.Area.HasValue);
            Assert.IsTrue(HasMenuSlot());
        }

        [UnityTest]
        public IEnumerator HomeBannerFollowsReadinessLanguageAndNavigation()
        {
            Assert.IsFalse(HasMenuSlot());
            provider.MenuBannerReady = true;
            yield return null;
            yield return null;
            Assert.IsTrue(HasMenuSlot());
            Assert.IsTrue(provider.Area.HasValue);
            var area = provider.Area.Value;
            Assert.Greater(area.Width, 0);
            Assert.Greater(area.Height, 0);
            var adRect = new Rect(area.X, area.Y, area.Width, area.Height);
            foreach (var button in view.GetComponentsInChildren<Button>())
            {
                var corners = new Vector3[4];
                ((RectTransform)button.transform).GetWorldCorners(corners);
                var screenRect = Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
                Assert.IsFalse(adRect.Overlaps(screenRect), button.name);
            }

            catalog.Select(LanguageChoice.English);
            catalog.Select(LanguageChoice.Russian);
            Assert.IsTrue(HasMenuSlot());
            Assert.AreEqual(area, provider.Area.Value);

            Click("Primary");
            Assert.AreEqual("game", view.Route);
            Assert.IsFalse(provider.Area.HasValue);
            Assert.IsFalse(HasMenuSlot());
            Click("Pause");
            Click("Home");
            Assert.AreEqual("home", view.Route);
            Assert.IsTrue(provider.Area.HasValue);
            provider.MenuBannerReady = false;
            yield return null;
            yield return null;
            Assert.IsFalse(provider.Area.HasValue);
            Assert.IsFalse(HasMenuSlot());

            provider.MenuBannerReady = true;
            yield return null;
            yield return null;
            Assert.IsTrue(HasMenuSlot());
            view.gameObject.SetActive(false);
            Assert.IsFalse(provider.Area.HasValue);
            provider.MenuBannerReady = false;
            view.gameObject.SetActive(true);
            yield return null;
            yield return null;
            Assert.IsFalse(HasMenuSlot());
        }

        [UnityTest]
        public IEnumerator ThirdFinishedRunReplaysOnceAfterDismissal()
        {
            string finishedId = null;
            for (int run = 1; run <= 3; run++)
            {
                // A board of red cubes with one vacant corner has exactly one spawn left.
                var snapshot = GameSession.Start(FreeModes.Flow, run).Snapshot();
                snapshot.tiles.Clear();
                for (int i = 0; i < 24; i++)
                    snapshot.tiles.Add(new TileSnapshot { id = i + 1, x = i % 5, y = i / 5, red = true });
                snapshot.nextId = 25;
                store.Save(snapshot);
                view.StartMode(FreeModes.Flow);
                view.Move(Direction.Right);
                Assert.AreEqual("result", view.Route);
                Assert.IsTrue(view.Runs.Session.Finished);
                Assert.AreEqual(run, store.Record(FreeModes.Flow).finishedRuns);
                Assert.AreEqual(0, provider.FullscreenShows);
                finishedId = view.Runs.Session.RunId;
                Click("Play again");
                if (run < 3)
                {
                    Assert.AreEqual("game", view.Route);
                    Assert.AreNotEqual(finishedId, view.Runs.Session.RunId);
                }
            }

            Assert.AreEqual(1, provider.FullscreenShows);
            Assert.AreEqual("result", view.Route);
            catalog.Select(LanguageChoice.Russian);
            Click("Play again");
            view.Back();
            Assert.AreEqual("result", view.Route);
            Assert.AreEqual(finishedId, view.Runs.Session.RunId);
            Assert.AreEqual(1, provider.FullscreenShows);
            provider.Dismiss();
            yield return null;
            yield return null;
            Assert.AreEqual("game", view.Route);
            var newId = view.Runs.Session.RunId;
            Assert.AreNotEqual(finishedId, newId);
            provider.Dismiss();
            yield return null;
            Assert.AreEqual(newId, view.Runs.Session.RunId);
        }

        private bool HasMenuSlot() => view.GetComponentsInChildren<RectTransform>()
            .Any(node => node.name == "Menu banner placement");

        private void Click(string name) =>
            view.GetComponentsInChildren<Button>().Single(button => button.name == name).onClick.Invoke();
    }
}
#endif
