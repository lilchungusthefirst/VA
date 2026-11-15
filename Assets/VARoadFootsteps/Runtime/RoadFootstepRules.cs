namespace VARoadFootsteps
{
    public enum RoadFootstepMode { Silent, Walking, Running }

    public static class RoadFootstepRules
    {
        public static RoadFootstepMode Select(bool active, bool grounded, bool climbing,
            bool onRoad, bool moving, bool sprinting, bool exhausted)
        {
            if (!active || !grounded || climbing || !onRoad || !moving) return RoadFootstepMode.Silent;
            return sprinting && !exhausted ? RoadFootstepMode.Running : RoadFootstepMode.Walking;
        }
    }
}
