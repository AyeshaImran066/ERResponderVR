namespace ERResponder.Patients
{
    /// <summary>How a patient's pupils respond to the penlight.</summary>
    public enum PupilState
    {
        /// <summary>Normal: constrict quickly under light, relax again in the dark.</summary>
        Reactive = 0,
        /// <summary>Dilated and non-reactive (e.g. serious head injury): no change under light.</summary>
        FixedDilated = 1,
    }

    /// <summary>START triage colours, plus None for an untagged patient.</summary>
    public enum TriageCategory
    {
        None = 0,
        /// <summary>Immediate.</summary>
        Red = 1,
        /// <summary>Delayed.</summary>
        Yellow = 2,
        /// <summary>Minor / walking wounded.</summary>
        Green = 3,
        /// <summary>Deceased or expectant.</summary>
        Black = 4,
    }
}
