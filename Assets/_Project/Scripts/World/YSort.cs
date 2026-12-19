using UnityEngine;
using UnityEngine.Rendering;

namespace MusicWorld.World
{
    /// <summary>
    /// Draws things lower on screen in front of things higher up (top-down depth).
    /// Everything under this object is drawn together as one group.
    /// </summary>
    [RequireComponent(typeof(SortingGroup))]
    public class YSort : MonoBehaviour
    {
        public bool isStatic;
        public float offset;

        SortingGroup _group;

        public static YSort Add(GameObject go, bool isStatic, float offset = 0f)
        {
            go.AddComponent<SortingGroup>();
            var y = go.AddComponent<YSort>();
            y.isStatic = isStatic;
            y.offset = offset;
            y.Apply();
            return y;
        }

        void Awake() => _group = GetComponent<SortingGroup>();

        void LateUpdate()
        {
            if (!isStatic) Apply();
        }

        public void Apply()
        {
            if (_group == null) _group = GetComponent<SortingGroup>();
            _group.sortingOrder = Mathf.RoundToInt((-transform.position.y + offset) * 100f);
        }
    }
}
