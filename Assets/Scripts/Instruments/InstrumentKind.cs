namespace ERResponder.Instruments
{
    /// <summary>
    /// What an instrument is. A socket only accepts the kind it is set to, so the
    /// oximeter cannot be snapped onto the arm and the cuff cannot be snapped onto a finger.
    /// </summary>
    public enum InstrumentKind
    {
        None = 0,
        PulseOximeter = 1,
        BloodPressureCuff = 2,
        Stethoscope = 3,
        Penlight = 4,
        TriageTag = 5,
        Forceps = 6,
        Bandage = 7,
    }

    /// <summary>Where on the patient a socket sits. Used for prompts and logging, not for matching.</summary>
    public enum BodySite
    {
        None = 0,
        Fingertip = 1,
        UpperArm = 2,
        Chest = 3,
        Wrist = 4,
        Eyes = 5,
        Wound = 6,
    }
}
