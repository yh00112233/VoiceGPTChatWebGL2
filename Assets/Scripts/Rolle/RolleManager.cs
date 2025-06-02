using LKZ.Commands.Chat;
using LKZ.Commands.Dance;
using LKZ.Commands.Mode;
using LKZ.Commands.Rolle;
using LKZ.Commands.Voice;
using LKZ.DependencyInject;
using LKZ.Enum;
using LKZ.TypeEventSystem;
using System;
using System.Collections;
using UnityEngine;

namespace LKZ.Rolle
{ 
    public interface IRollePosition
    {
        public Vector3 Position { get; }

        /// <summary>
        /// 角色显示的位置
        /// </summary>
        public Vector3 RolleShowPosition { get; }
    }

    public sealed class RolleManager : MonoBehaviour,  IRollePosition, IDRegisterBindingInterface, DIAwakeInterface
    { 
        [SerializeField]
        private Vector3 rolleMiddlePos; 

        [SerializeField]
        private string  DefaultRolleName;

        public float switchRolleSpeed = 1f;

        public RolleControl  RolleControl ;

        [Inject]
        private IRegisterCommand RegisterCommand { get; set; }


        public AudioSource AudioSource => RolleControl.AudioSource;
         
        public Vector3 Position => RolleControl.transform.position;

        public Vector3 RolleShowPosition => rolleMiddlePos;

        private ShuZiRenModeType modeType;
        private int currentDanceValue;

        public float switchDancePosResetSpeed = 2f;


        static readonly Quaternion defaultRotation = Quaternion.Euler(0, 180, 0);
        public void OnAwake()
        {
            SwitchRolleCommandCallback(new SwitchRolleCommand {  roleName=this.DefaultRolleName });

            RegisterCommand.Register<ChatGPTStartTalkCommand>(ChatGPTStartTalkCommandCallback);
            RegisterCommand.Register<SettingVoiceRecognitionCommand>(SettingVoiceRecognitionCommandCallback);
            RegisterCommand.Register<SwitchShuZiRenModeCommand>(SwitchShuZiRenModeCommandCallback);
            RegisterCommand.Register<SwitchShuZiRenDanceCommand>(SwitchShuZiRenDanceCommandCallback);
            RegisterCommand.Register<RoleSettingCommand>(RoleSettingCommandCallback);

            RegisterCommand.Register<SwitchRolleCommand>(SwitchRolleCommandCallback);
            RegisterCommand.Register<GenerateFinishCommand>(GenerateFinishCommandCallback);
        }

        public float PlaySaluteAnimationDelay = 1f;
    

        private void GenerateFinishCommandCallback(GenerateFinishCommand command)
        {
            RolleControl .SetAnimationTalk(false);
        }


        /// <summary>
        /// 角色预设回调
        /// </summary>
        /// <param name="command"></param>
        private void RoleSettingCommandCallback(RoleSettingCommand command)
        {
            RolleControl .SetAnimationTalk(false);
        }

        void IDRegisterBindingInterface.DIRegisterBinding(IRegisterBinding registerBinding)
        { 
            registerBinding.Binding<IRollePosition>().To(this);
        }

        private bool isSwitch;

        private void SwitchShuZiRenDanceCommandCallback(SwitchShuZiRenDanceCommand command)
        {
            currentDanceValue = command.danceValue;
            SetCurrentAnimationMode();
        }

        string currentRoleName;
        private void SwitchRolleCommandCallback(SwitchRolleCommand obj)
        {
            if (this.currentRoleName == obj.roleName)
                return;

            Debug.Log(obj.roleName);
            this.currentRoleName = obj.roleName;

            var go = Resources.Load<GameObject>(this.currentRoleName);

            if(RolleControl)
            Destroy(RolleControl.gameObject);
            RolleControl = Instantiate(go, this.rolleMiddlePos, Quaternion.Euler(0, 180, 0), base.transform).GetComponent<RolleControl>();
            RolleControl .RolleEnable(); 
        }
          

        private void SettingVoiceRecognitionCommandCallback(SettingVoiceRecognitionCommand obj)
        {
            if (obj.IsStartVoiceRecognition)
                RolleControl .SetAnimationTalk(false);
        }

        private void ChatGPTStartTalkCommandCallback(ChatGPTStartTalkCommand obj)
        {
            RolleControl.SetAnimationTalk(true);
        }
         

        private void SwitchShuZiRenModeCommandCallback(SwitchShuZiRenModeCommand command)
        {
            modeType = command.modeType;

            SetCurrentAnimationMode();
        }

        private void SetCurrentAnimationMode()
        {
            RolleControl .SetDongZuo(-1);

            switch (modeType)
            {
                case ShuZiRenModeType.Dance:
                    {
                        StartCoroutine(SwitchDanceResetPosCoroutine(() =>
                        {
                            RolleControl .AnimationRoot = true;
                            RolleControl .SetDanceAnimation(currentDanceValue);
                        }));
                    }
                    break;
                case ShuZiRenModeType.biaoqing:
                case ShuZiRenModeType.dongzuo:
                case ShuZiRenModeType.Chat:
                    { 
                        RolleControl.SetDanceAnimation(-1);
                        StartCoroutine(SwitchDanceResetPosCoroutine(null));
                        RolleControl.SetAnimationTalk(false); 
                    }
                    break; 
            }
        }

        private IEnumerator SwitchDanceResetPosCoroutine(Action finishCalback)
        {
            var roller = RolleControl ;
            roller.AnimationRoot = false;
            float t = 0;
            var currentPos = roller.transform.localPosition;
            var currentAngle = roller.transform.localRotation;
            while (t < 1f)
            {
                t += Time.deltaTime * this.switchDancePosResetSpeed;
                t = Mathf.Clamp01(t);
                currentPos = Vector3.Slerp(currentPos, this.rolleMiddlePos, t);
                roller.transform.localPosition = currentPos;

                roller.transform.localRotation = Quaternion.Lerp(currentAngle, defaultRotation, t);
                yield return null;
            }
            yield return null;
            finishCalback?.Invoke();
        }
    }
}
