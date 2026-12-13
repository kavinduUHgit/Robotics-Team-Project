using DeskBuddy.Brain;
using DeskBuddy.Core;

namespace DeskBuddy.Behaviours
{
    /// <summary>
    /// Publish one event (and optionally a toast) and finish: used at the end of routines so the
    /// expression layer can chirp and flash ("Here I am!", "Break time!").
    /// </summary>
    public class AnnounceBehaviour : BehaviourBase
    {
        readonly RobotEventType _type;
        readonly string _code, _message;
        readonly ToastKind? _toast;

        /// <summary>Create it.</summary>
        public AnnounceBehaviour(RobotEventType type, string code, string message, ToastKind? toast = null) : base("Announce")
        {
            _type = type; _code = code; _message = message; _toast = toast;
        }

        /// <inheritdoc/>
        public override MotorRequest Tick(BlackBoard bb, float dt)
        {
            if (Status != BehaviourStatus.Running) return MotorRequest.Stop;
            EventBus.Publish(_type, _code, _message);
            if (_toast.HasValue) Toasts.Show(_message, _toast.Value);
            return Succeed(_message);
        }
    }
}
