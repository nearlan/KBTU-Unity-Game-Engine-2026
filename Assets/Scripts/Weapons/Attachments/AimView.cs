namespace RUSH.Weapons.Attachments
{
    public readonly struct AimView
    {
        public AimView(float fieldOfView, float armsFieldOfView, float eyeHeight)
        {
            FieldOfView = fieldOfView;
            ArmsFieldOfView = armsFieldOfView;
            EyeHeight = eyeHeight;
        }

        public float FieldOfView { get; }
        public float ArmsFieldOfView { get; }
        public float EyeHeight { get; }
    }
}
