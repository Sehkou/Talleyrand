using Talleyrand.Events.StateMachine;

public sealed class NewEnumChannelStateMachine : ChannelStateMachine<NewEnum>
{
    protected override void InitStates()
    {
        RegisterState(NewEnum.Walking, new NewEnumWalkingState());
        RegisterState(NewEnum.Running, new NewEnumRunningState());
        RegisterState(NewEnum.Jumping, new NewEnumJumpingState());
    }
}
