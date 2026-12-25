using Talleyrand.Events.StateMachine;

public sealed class TestEnumChannelStateMachine : ChannelStateMachine<TestEnum>
{
    protected override void InitStates()
    {
        RegisterState(TestEnum.None, new TestEnumNoneState());
    }
}
