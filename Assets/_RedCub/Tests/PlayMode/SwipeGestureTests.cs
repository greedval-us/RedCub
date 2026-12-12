using System.Collections.Generic;
using NUnit.Framework;
using RedCub.Domain;
using RedCub.Presentation;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using TouchPhase = UnityEngine.InputSystem.TouchPhase;

namespace RedCub.Tests
{
    public class SwipeGestureTests
    {
        private GameObject root;
        private Touchscreen screen;
        private SwipeInput input;
        private Vector2 center;
        private readonly List<Direction> moves = new List<Direction>();

        [SetUp]
        public void SetUp()
        {
            moves.Clear();
            screen = InputSystem.AddDevice<Touchscreen>();
            root = new GameObject("Gesture test", typeof(RectTransform), typeof(Canvas), typeof(SwipeInput));
            root.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var area = new GameObject("Touch area", typeof(RectTransform)).GetComponent<RectTransform>();
            area.SetParent(root.transform, false);
            area.sizeDelta = new Vector2(200, 200);
            Canvas.ForceUpdateCanvases();
            center = RectTransformUtility.WorldToScreenPoint(null, area.position);
            input = root.GetComponent<SwipeInput>();
            input.boardArea = area;
            input.Initialize(() => true, moves.Add, () => {}, .032f);
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(root);
            InputSystem.RemoveDevice(screen);
        }

        private void Touch(TouchPhase phase, Vector2 offset, int id=1)
        {
            InputSystem.QueueStateEvent(screen, new TouchState {touchId=id, phase=phase, position=center+offset});
            InputSystem.Update();
            input.SendMessage("Update");
        }

        [Test]
        public void StartsAtThresholdWhileHeldAndEmitsOncePerTouch()
        {
            Touch(TouchPhase.Began, Vector2.zero);
            Touch(TouchPhase.Moved, new Vector2(3, 2));
            Assert.IsEmpty(moves);
            Touch(TouchPhase.Moved, new Vector2(11, 2));
            CollectionAssert.AreEqual(new[]{Direction.Right}, moves);
            Touch(TouchPhase.Moved, new Vector2(-28, 10));
            Touch(TouchPhase.Ended, new Vector2(-32, 10));
            CollectionAssert.AreEqual(new[]{Direction.Right}, moves);
            Touch(TouchPhase.Began, Vector2.zero, 2);
            Touch(TouchPhase.Moved, Vector2.up*15, 2);
            CollectionAssert.AreEqual(new[]{Direction.Right,Direction.Up}, moves);
        }

        [Test]
        public void OutsideCancelledAndInterruptedTouchesCannotIssueMoves()
        {
            Touch(TouchPhase.Began, Vector2.right*130);
            Touch(TouchPhase.Moved, Vector2.zero);
            Touch(TouchPhase.Ended, Vector2.zero);
            Touch(TouchPhase.Began, Vector2.zero, 2);
            Touch(TouchPhase.Canceled, Vector2.up*30, 2);
            Touch(TouchPhase.Began, Vector2.zero, 3);
            input.Cancel();
            Touch(TouchPhase.Moved, Vector2.up*30, 3);
            Touch(TouchPhase.Ended, Vector2.up*30, 3);
            Assert.IsEmpty(moves);
        }
    }
}
