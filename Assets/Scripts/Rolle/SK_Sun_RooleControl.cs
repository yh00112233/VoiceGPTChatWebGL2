using MagicaCloth;
using System;
using System.Collections;
using UnityEngine;

namespace LKZ.Rolle
{
    internal class SK_Sun_RooleControl : RolleControl
    { 

        public GameObject[] magicaVirtualGos;
        public MagicaMeshSpring[]  magicaMeshSprings;

        public float defaultWeight = 0.3f;

        private Coroutine coroutine;
        protected override void Awake()
        {
            base.Awake();
            SetBlendWeight(0); 
        }
        internal override void SetAnimationTalk(bool value)
        {
            base.SetAnimationTalk(value);

            SetBlendWeight(0);
        }

        internal override void SetDanceAnimation(int value)
        {
            base.SetDanceAnimation(value);

            if (value == -1)
            {
                SetBlendWeight(0);
            }
            else
            {
                SetBlendWeight(defaultWeight); 
            }
        }

        private void SetBlendWeight(float target)
        { 
            if(!object.ReferenceEquals(null, coroutine))
                StopCoroutine(coroutine);

            bool isClose= target == 0;
            if (!isClose)
            {
                foreach (var item in this.magicaVirtualGos)
                {
                    item.SetActive(true);
                }

                foreach (var item in this.magicaMeshSprings)
                {
                    item.gameObject.SetActive(true);
                }
            }
            coroutine = StartCoroutine(SetBlendWeightCoroutine(target, () =>
            { 

                if (isClose)
                {
                    foreach (var item in this.magicaVirtualGos)
                    {
                        item.SetActive(false);
                    }

                    foreach (var item in this.magicaMeshSprings)
                    {
                        item.gameObject.SetActive(false);
                    }
                }
            }));
        }

        IEnumerator SetBlendWeightCoroutine(float target, Action finishCallback)
        {
            float t = 0;
            while (t < 1f)
            {
                t += Time.deltaTime;
                t = Mathf.Clamp01(t);

                foreach (var item in magicaMeshSprings)
                {
                    item.BlendWeight= Mathf.Lerp(item.BlendWeight, target, t);
                }
                yield return null;
            } 
            finishCallback?.Invoke();
        }
    }
}
