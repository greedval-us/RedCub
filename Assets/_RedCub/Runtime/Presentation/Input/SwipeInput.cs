using System;
using RedCub.Domain;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using TouchPhase = UnityEngine.InputSystem.TouchPhase;

namespace RedCub.Presentation
{
    public sealed class SwipeInput : MonoBehaviour
    {
        public RectTransform boardArea;
        private readonly Vector3[] corners = new Vector3[4];
        private Func<bool> canAccept;
        private Action<Direction> move;
        private Action back;
        private float thresholdFraction, threshold;
        private Vector2 origin;
        private TouchControl owner;
        private int finger;
        private bool tracking, waitForTouches, waitForMouse;

        public void Initialize(Func<bool> canAccept, Action<Direction> move, Action back, float thresholdFraction)
        {
            this.canAccept = canAccept;
            this.move = move;
            this.back = back;
            this.thresholdFraction = thresholdFraction;
            Cancel();
        }

        public void Cancel()
        {
            tracking = false;
            owner = null;
            waitForTouches = AnyPressed(Touchscreen.current);
            waitForMouse = Mouse.current?.leftButton.isPressed == true;
        }

        private void Begin(Vector2 position)
        {
            tracking = boardArea != null && RectTransformUtility.RectangleContainsScreenPoint(boardArea, position);
            if (!tracking) return;
            origin = position;
            boardArea.GetWorldCorners(corners);
            threshold = Mathf.Max(6f, Vector3.Distance(corners[0], corners[3]) * thresholdFraction);
        }

        private void Sample(Vector2 position)
        {
            if (!tracking) return;
            Vector2 delta = position - origin;
            if (Mathf.Max(Mathf.Abs(delta.x), Mathf.Abs(delta.y)) < threshold) return;
            tracking = false;
            move(Mathf.Abs(delta.x) >= Mathf.Abs(delta.y)
                ? (delta.x > 0 ? Direction.Right : Direction.Left)
                : (delta.y > 0 ? Direction.Up : Direction.Down));
        }

        private static bool AnyPressed(Touchscreen screen)
        {
            if (screen == null) return false;
            foreach (var touch in screen.touches)
                if (touch.press.isPressed) return true;
            return false;
        }

        private bool ReadTouch(Touchscreen screen)
        {
            if (screen == null) return false;
            if (waitForTouches)
            {
                waitForTouches = AnyPressed(screen);
                if (waitForTouches) return true;
            }
            if (owner == null)
            {
                foreach (var touch in screen.touches)
                {
                    if (!touch.press.wasPressedThisFrame) continue;
                    owner = touch;
                    finger = touch.touchId.ReadValue();
                    // The press and first motion may arrive in the same input update.
                    Begin(touch.startPosition.ReadValue());
                    break;
                }
            }
            if (owner == null) return AnyPressed(screen);
            var active = owner;
            if (active.touchId.ReadValue() == finger && active.phase.ReadValue() != TouchPhase.Canceled)
                Sample(active.position.ReadValue());
            if (!active.press.isPressed || active.touchId.ReadValue() != finger)
            {
                tracking = false;
                owner = null;
                waitForTouches = AnyPressed(screen);
            }
            return true;
        }

        private void Update()
        {
            if (canAccept == null) return;
            var keyboard = Keyboard.current;
            if (keyboard?.escapeKey.wasPressedThisFrame == true) { Cancel(); back(); return; }
            if (!canAccept()) { if (tracking || owner != null) Cancel(); return; }
            if (ReadTouch(Touchscreen.current)) return;
            var mouse = Mouse.current;
            if (mouse != null)
            {
                if (waitForMouse) waitForMouse = mouse.leftButton.isPressed;
                else
                {
                    var point = mouse.position.ReadValue();
                    if (mouse.leftButton.wasPressedThisFrame) Begin(point);
                    if (mouse.leftButton.isPressed || mouse.leftButton.wasReleasedThisFrame) Sample(point);
                    if (mouse.leftButton.wasReleasedThisFrame) tracking = false;
                }
            }
            if (keyboard == null || tracking) return;
            if (keyboard.leftArrowKey.wasPressedThisFrame) move(Direction.Left);
            else if (keyboard.rightArrowKey.wasPressedThisFrame) move(Direction.Right);
            else if (keyboard.upArrowKey.wasPressedThisFrame) move(Direction.Up);
            else if (keyboard.downArrowKey.wasPressedThisFrame) move(Direction.Down);
        }

        private void OnDisable() => Cancel();
    }
}
