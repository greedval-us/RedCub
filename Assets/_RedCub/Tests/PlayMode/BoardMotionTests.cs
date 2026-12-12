#if UNITY_EDITOR
using System.Collections;
using NUnit.Framework;
using RedCub.Application;
using RedCub.Domain;
using RedCub.Presentation;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace RedCub.Tests
{
    public sealed class BoardMotionTests
    {
        private static VisualTheme Theme() =>
            AssetDatabase.LoadAssetAtPath<VisualTheme>("Assets/_RedCub/Configs/EndlessTheme.asset");

        [Test]
        public void ShortAndLongSlidesHaveIntermediatePositionsBeforePlayReturns()
        {
            var root = new GameObject("Immediate slide", typeof(RectTransform), typeof(Canvas), typeof(BoardView));
            try
            {
                var initial = new BoardState(new[]
                {
                    new PlacedBlock(new Cell(1, 0), Block.Normal(1, 0, 1)),
                    new PlacedBlock(new Cell(4, 1), Block.Normal(2, 1, 1))
                });
                var view = root.GetComponent<BoardView>();
                view.Initialize(Theme(), 250, initial, false);
                var move = new MoveEngine().Calculate(initial, Direction.Left);
                var turn = new SessionTurn(move, move.Board, null);
                var shortSlide = (RectTransform)root.transform.Find("Tiles/Tile 1");
                var longSlide = (RectTransform)root.transform.Find("Tiles/Tile 2");
                view.Play(turn, false, null);
                Assert.IsTrue(view.Busy);
                Assert.That(shortSlide.anchoredPosition.x, Is.GreaterThan(25f).And.LessThan(75f));
                Assert.That(longSlide.anchoredPosition.x, Is.GreaterThan(25f).And.LessThan(225f));
                Assert.That(225f - longSlide.anchoredPosition.x, Is.GreaterThan(75f - shortSlide.anchoredPosition.x));
                view.Sync(initial);
                bool done = false;
                view.Play(turn, true, () => done = true);
                Assert.IsTrue(done);
                Assert.IsFalse(view.Busy);
                Assert.AreEqual(25f, shortSlide.anchoredPosition.x);
                Assert.AreEqual(25f, longSlide.anchoredPosition.x);
            }
            finally { Object.Destroy(root); }
        }

        [UnityTest]
        public IEnumerator ChainedSlidesReuseTileViewsAndReleaseInputWhileTheSpawnPulses()
        {
            var root = new GameObject("Chained slides", typeof(RectTransform), typeof(Canvas), typeof(BoardView));
            try
            {
                var game = GameSession.Start(FreeModes.Flow, 44);
                var view = root.GetComponent<BoardView>();
                view.Initialize(Theme(), 250, game.Board, false);
                var tileLayer = root.transform.Find("Tiles");
                var initialLabels = root.GetComponentsInChildren<TextMeshProUGUI>(true);
                Assert.AreEqual(BoardState.Size * BoardState.Size, initialLabels.Length);

                int completed = 0;
                bool allSpawnsVisible = true;
                bool inputReleased = true;
                void Next()
                {
                    if (completed == 8 || !game.TrySuggestMove(out var hint)) return;
                    var turn = game.Swipe(hint.Direction);
                    view.Play(turn, false, () =>
                    {
                        completed++;
                        inputReleased &= !view.Busy;
                        var spawn = tileLayer.Find("Tile " + turn.Spawn.BlockId);
                        allSpawnsVisible &= spawn != null && spawn.localScale.x > 0 && spawn.localScale.x < 1;
                        Next();
                    });
                }

                Next();
                float deadline = Time.realtimeSinceStartup + 5f;
                while (completed < 8 && Time.realtimeSinceStartup < deadline) yield return null;
                Assert.AreEqual(8, completed);
                Assert.IsTrue(inputReleased);
                Assert.IsTrue(allSpawnsVisible);
                CollectionAssert.AreEquivalent(initialLabels, root.GetComponentsInChildren<TextMeshProUGUI>(true));
                Assert.AreEqual(game.Board.Count, tileLayer.childCount);
                yield return new WaitForSecondsRealtime(.18f);
                foreach (var placed in game.Board.Occupied())
                {
                    var tile = (RectTransform)tileLayer.Find("Tile " + placed.Block.Id);
                    Assert.AreEqual(new Vector2(25 + 50 * placed.Cell.X, -25 - 50 * placed.Cell.Y), tile.anchoredPosition);
                    Assert.That(tile.localScale.x, Is.EqualTo(1f).Within(.001f));
                }
            }
            finally { Object.Destroy(root); }
        }

        [UnityTest]
        public IEnumerator InterruptedSlideRestoresMergeAndSpawnWithoutCompletingOldAnimation()
        {
            var root = new GameObject("Board motion fixture", typeof(RectTransform), typeof(Canvas), typeof(BoardView));
            try
            {
                var view = root.GetComponent<BoardView>();
                var theme = Theme();
                var initial = new BoardState(new[]
                {
                    new PlacedBlock(new Cell(0, 0), Block.Normal(1, 1, 1)),
                    new PlacedBlock(new Cell(4, 0), Block.Normal(2, 1, 1))
                });
                view.Initialize(theme, 250, initial, false);
                var move = new MoveEngine().Calculate(initial, Direction.Left);
                var arrival = Block.Obstacle(3);
                var cell = new Cell(4, 2);
                var spawn = new TurnEvent(TurnEventKind.Spawn, arrival.Id, cell, cell, result: arrival);
                var turn = new SessionTurn(move, move.Board.Place(cell, arrival), spawn);
                bool callbackRan = false;
                view.Play(turn, false, () => callbackRan = true);
                Assert.IsTrue(view.Busy);

                root.SetActive(false);
                root.SetActive(true);
                yield return null;
                Assert.IsFalse(view.Busy);
                Assert.IsFalse(callbackRan);
                var tiles = root.transform.Find("Tiles");
                Assert.AreEqual(2, tiles.childCount);
                var merged = tiles.Find("Tile 1");
                Assert.AreEqual("2", merged.GetComponentInChildren<TextMeshProUGUI>().text);
                Assert.AreEqual(theme.NumberInk(1), merged.GetComponentInChildren<TextMeshProUGUI>().color);
                var obstacle = tiles.Find("Tile 3").GetComponent<Image>();
                Assert.AreEqual(theme.Get("red"), obstacle.sprite);
                Assert.AreEqual(new Vector2(225, -125), obstacle.rectTransform.anchoredPosition);
                Assert.AreEqual(Vector3.one, obstacle.rectTransform.localScale);
            }
            finally
            {
                Object.Destroy(root);
            }
        }
    }
}
#endif
