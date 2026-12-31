using UnityEngine;

namespace TimeMachine.UI
{
    [RequireComponent(typeof(RectTransform))]
    public class SafeAreaFitter : MonoBehaviour
    {
        private const float MinimumUsableCoverage = 0.5f;

        private RectTransform _rectTransform;
        private Rect _lastSafeArea = new Rect(-1f, -1f, -1f, -1f);
        private Vector2Int _lastScreenSize = Vector2Int.zero;
        private bool _applied;

        private void Awake()
        {
            _rectTransform = GetComponent<RectTransform>();
            ApplySafeArea();
        }

        private void OnEnable()
        {
            ApplySafeArea();
        }

        private void Update()
        {
            if (Screen.width <= 0 || Screen.height <= 0)
            {
                return;
            }

            Rect safeArea = Screen.safeArea;
            if (!_applied ||
                _lastSafeArea != safeArea ||
                _lastScreenSize.x != Screen.width ||
                _lastScreenSize.y != Screen.height ||
                IsCollapsed())
            {
                ApplySafeArea();
            }
        }

        public void ApplySafeArea()
        {
            if (_rectTransform == null)
            {
                _rectTransform = GetComponent<RectTransform>();
            }
            if (_rectTransform == null || Screen.width <= 0 || Screen.height <= 0)
            {
                return;
            }

            Rect safeArea = Screen.safeArea;
            _lastSafeArea = safeArea;
            _lastScreenSize = new Vector2Int(Screen.width, Screen.height);
            _applied = true;

            ComputeSafeAreaAnchors(safeArea, Screen.width, Screen.height, out Vector2 anchorMin, out Vector2 anchorMax);
            _rectTransform.anchorMin = anchorMin;
            _rectTransform.anchorMax = anchorMax;
            _rectTransform.offsetMin = Vector2.zero;
            _rectTransform.offsetMax = Vector2.zero;
        }

        /// <summary>
        /// Converts Screen.safeArea (pixels) into normalized RectTransform anchors.
        /// Falls back to the full screen when the device reports an empty, negative,
        /// out-of-bounds or implausibly small safe area (observed on some Android
        /// GameActivity/edge-to-edge devices, where the whole HUD would collapse).
        /// </summary>
        public static void ComputeSafeAreaAnchors(Rect safeArea, int screenWidth, int screenHeight,
            out Vector2 anchorMin, out Vector2 anchorMax)
        {
            anchorMin = Vector2.zero;
            anchorMax = Vector2.one;

            if (screenWidth <= 0 || screenHeight <= 0)
            {
                return;
            }

            if (float.IsNaN(safeArea.x) || float.IsNaN(safeArea.y) ||
                float.IsNaN(safeArea.width) || float.IsNaN(safeArea.height) ||
                float.IsInfinity(safeArea.x) || float.IsInfinity(safeArea.y) ||
                float.IsInfinity(safeArea.width) || float.IsInfinity(safeArea.height))
            {
                return;
            }

            if (safeArea.width <= 0f || safeArea.height <= 0f)
            {
                return;
            }

            float xMin = Mathf.Clamp01(safeArea.xMin / screenWidth);
            float yMin = Mathf.Clamp01(safeArea.yMin / screenHeight);
            float xMax = Mathf.Clamp01(safeArea.xMax / screenWidth);
            float yMax = Mathf.Clamp01(safeArea.yMax / screenHeight);

            if (xMax - xMin < MinimumUsableCoverage || yMax - yMin < MinimumUsableCoverage)
            {
                return;
            }

            anchorMin = new Vector2(xMin, yMin);
            anchorMax = new Vector2(xMax, yMax);
        }

        private bool IsCollapsed()
        {
            if (_rectTransform == null)
            {
                return true;
            }
            return (_rectTransform.anchorMax.x - _rectTransform.anchorMin.x) < MinimumUsableCoverage ||
                   (_rectTransform.anchorMax.y - _rectTransform.anchorMin.y) < MinimumUsableCoverage;
        }

        public static void ReapplyAll()
        {
            SafeAreaFitter[] fitters = Object.FindObjectsByType<SafeAreaFitter>(
                FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < fitters.Length; i++)
            {
                if (fitters[i] != null)
                {
                    fitters[i].ApplySafeArea();
                }
            }
        }
    }
}
