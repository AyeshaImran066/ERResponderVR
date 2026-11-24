namespace ERResponder.Instruments
{
    /// <summary>
    /// What the pulse oximeter reads from a patient. Put a component that implements this on the
    /// patient root (the parent of the fingertip socket); the oximeter finds it with
    /// GetComponentInParent from the socket it is clipped to, so nothing has to be wired by hand.
    /// PatientOximetry implements it today; the shared patient vitals data can implement it later.
    /// </summary>
    public interface IOximetrySource
    {
        int spo2Percent { get; }   // 0-100
        int pulseBpm { get; }      // beats per minute
    }
}
