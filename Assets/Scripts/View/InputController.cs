using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.EnhancedTouch;
using Touch = UnityEngine.InputSystem.EnhancedTouch.Touch;
using TouchPhase = UnityEngine.InputSystem.TouchPhase;

namespace CutNFold
{
    internal sealed class InputController : MonoBehaviour
    {
        private PaperDocument document;
        private PrototypeView view;
        private Finger finger;
        private bool touchBlocked;
        private bool tracking;
        private bool startedOnBoard;
        private bool dragged;
        private float startTime;
        private Rect gestureBoard;
        private Vector2 start;
        private Vector2 paperStart;

        public void Initialize(PaperDocument model, PrototypeView prototype)
        {
            document = model;
            view = prototype;
        }

        private void OnEnable() => EnhancedTouchSupport.Enable();

        private void OnDisable()
        {
            Cancel();
            EnhancedTouchSupport.Disable();
        }

        private void OnApplicationFocus(bool focused)
        {
            if (!focused) Cancel();
        }

        private void Update()
        {
            var touches = Touch.activeTouches;
            if (touches.Count > 1)
            {
                touchBlocked = true;
                Cancel();
                return;
            }

            if (touches.Count != 0)
            {
                if (!touchBlocked) UpdateTouch(touches[0]);
                return;
            }

            if (finger != null) Cancel();
            touchBlocked = false;
            UpdateMouse();
        }

        private void UpdateMouse()
        {
            Mouse mouse = Mouse.current;
            if (mouse == null) return;
            Vector2 position = mouse.position.ReadValue();
            if (mouse.leftButton.wasPressedThisFrame) Begin(position);
            if (mouse.leftButton.wasReleasedThisFrame) End(position);
            else if (mouse.leftButton.isPressed) Move(position);
        }

        private void UpdateTouch(Touch touch)
        {
            if (touch.phase == TouchPhase.Began)
            {
                Cancel();
                finger = touch.finger;
                Begin(touch.screenPosition);
                return;
            }

            if (touch.finger != finger) return;
            if (touch.phase == TouchPhase.Ended) End(touch.screenPosition);
            else if (touch.phase == TouchPhase.Canceled) Cancel();
            else Move(touch.screenPosition);
        }

        private void Begin(Vector2 position)
        {
            if (view.IsOverControl(position)) return;
            gestureBoard = view.BoardOnScreen();
            tracking = true;
            dragged = false;
            startTime = Time.unscaledTime;
            start = position;
            startedOnBoard = gestureBoard.Contains(position);
            paperStart = view.ToPaper(position);
        }

        private void Move(Vector2 position)
        {
            if (!tracking) return;
            if (view.BlocksGameplay || gestureBoard != view.BoardOnScreen())
            {
                Cancel();
                return;
            }

            float threshold = Mathf.Max(7, gestureBoard.width * 0.023f);
            dragged |= (position - start).sqrMagnitude >= threshold * threshold;
            if (dragged) view.Preview(IsDrawingLine(position), start, position);
        }

        private bool IsDrawingLine(Vector2 position)
        {
            if (document.Mode == PaperMode.Select) return false;
            if (startedOnBoard) return true;
            if (start.y >= gestureBoard.yMin && start.y < gestureBoard.yMax) return false;

            float first = 0;
            float last = 1;
            return GeometryCalculator.ClipLineToRect(gestureBoard, start, position - start, ref first, ref last);
        }

        private void End(Vector2 position)
        {
            Move(position);
            bool wasTracking = tracking;
            Cancel();
            if (!wasTracking) return;

            if (!dragged)
                ApplyTap(position);
            else if (IsDrawingLine(position))
                document.ApplyLine(paperStart, view.ToPaper(position));
            else if (!startedOnBoard)
                ApplyBackgroundSwipe(position - start);
        }

        private void ApplyTap(Vector2 position)
        {
            if (Time.unscaledTime - startTime > 0.45f || view.IsOverControl(position)) return;
            if (document.Mode != PaperMode.Select)
            {
                document.CycleMode();
                return;
            }

            if (startedOnBoard) document.SelectFragment(view.ToPaper(position));
        }

        private void ApplyBackgroundSwipe(Vector2 delta)
        {
            float horizontal = Mathf.Abs(delta.x);
            if (horizontal < Mathf.Max(20, gestureBoard.width * 0.13f) ||
                horizontal < Mathf.Abs(delta.y) * 1.4f) return;
            if (delta.x < 0) document.Undo();
            else document.Unfold();
        }

        private void Cancel()
        {
            if (tracking) view.Preview(false);
            tracking = false;
            finger = null;
        }
    }
}
