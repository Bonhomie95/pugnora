namespace Pugnora.Controls
{
    public enum Intent { None, Jab, Cross, HookLeft, HookRight, Uppercut, Block, SlipLeft, SlipRight, StepIn, StepOut, Clinch, Duck, Taunt, StepLeft, StepRight }

    public readonly struct FightAction
    {
        public readonly Intent Intent;
        public readonly float Power; // 0..1
        public FightAction(Intent intent, float power) { Intent = intent; Power = power; }
    }
}
