using MagicaCloth;
using System;
using System.Collections;
using UnityEngine;

namespace LKZ.Rolle
{
    internal class SK_MINA_RoleControl : RolleControl
    { 
        public MagicaBoneSpring  magicaBone;

        public float danceWeight = 0.3f;
        public float defualtWeight = 1.0f;

        private Coroutine coroutine;
        protected override void Awake()
        {
            base.Awake();
            SetBlendWeight(defualtWeight);
        }
        internal override void SetAnimationTalk(bool value)
        {
            base.SetAnimationTalk(value);

            SetBlendWeight(defualtWeight);
        }

        internal override void SetDanceAnimation(int value)
        {
            base.SetDanceAnimation(value);

            if (value == -1)
            {
                SetBlendWeight(defualtWeight);
            }
            else
            {
                SetBlendWeight(danceWeight);
            }
        }

        private void SetBlendWeight(float target)
        {
            if (!object.ReferenceEquals(null, coroutine))
                StopCoroutine(coroutine);
             
            coroutine = StartCoroutine(SetBlendWeightCoroutine(target, null));
        }

        IEnumerator SetBlendWeightCoroutine(float target, Action finishCallback)
        {
            float t = 0;
            while (t < 1f)
            {
                t += Time.deltaTime;
                t = Mathf.Clamp01(t);
                 
                    magicaBone.BlendWeight = Mathf.Lerp(magicaBone.BlendWeight, target, t); 
                yield return null;
            }
            finishCallback?.Invoke();
        }
    }
}
