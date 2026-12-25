using Talleyrand.Events.StateMachine;

public sealed class PlayerChannelStateMachine : ChannelStateMachine<PlayerState>
{
    protected override void InitStates()
    {
        RegisterState(PlayerState.Wallk, new PlayerWallkState());
        RegisterState(PlayerState.Jump, new PlayerJumpState());
        RegisterState(PlayerState.Fall, new PlayerFallState());
        RegisterState(PlayerState.Sprint, new PlayerSprintState());
    }
}
