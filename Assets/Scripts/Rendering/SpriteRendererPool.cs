using System.Collections.Generic;
using UnityEngine;

namespace BuildATower
{
    public sealed class SpriteRendererPool
    {
        readonly Stack<SpriteRenderer> _free = new();

        public SpriteRenderer Get(Transform parent, string name, int sortingOrder)
        {
            SpriteRenderer sr = null;
            while (_free.Count > 0 && sr == null)
                sr = _free.Pop();
            if (sr == null)
            {
                var go = new GameObject(name);
                sr = go.AddComponent<SpriteRenderer>();
            }
            sr.gameObject.name = name;
            sr.transform.SetParent(parent, false);
            sr.transform.localPosition = Vector3.zero;
            sr.transform.localRotation = Quaternion.identity;
            sr.transform.localScale = Vector3.one;
            sr.sortingOrder = sortingOrder;
            sr.color = Color.white;
            sr.flipX = false;
            sr.flipY = false;
            sr.enabled = true;
            return sr;
        }

        public void Release(SpriteRenderer sr)
        {
            if (sr == null) return;
            sr.enabled = false;
            sr.sprite = null;
            _free.Push(sr);
        }
    }
}
