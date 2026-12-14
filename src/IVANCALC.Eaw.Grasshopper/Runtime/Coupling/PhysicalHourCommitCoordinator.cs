namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>
/// A single fail-stop boundary for physically prepared purchases. All source
/// identities and amounts have already passed Prepare before execution of the
/// nested acceptance callback. The callback is invoked exactly once. On its
/// exception, no audit purchase is confirmed and the guards become terminal.
/// This deliberately does NOT claim to roll back controllers already mutated
/// inside a failing nested callback.
/// </summary>
public static class PhysicalHourCommitCoordinator
{
    public static void CommitPrepared(AcceptedDeviceEnergyTransaction energy,
        AcceptedDeviceEnergyTransaction.PreparedHour purchase,Action physicalCommit)
        => CommitPrepared(energy,purchase,null,null,physicalCommit);

    internal static void CommitPrepared(AcceptedDeviceEnergyTransaction energy,
        AcceptedDeviceEnergyTransaction.PreparedHour purchase,
        CrossServiceDeviceHourAdmission? crossService,
        AcceptedDeviceEnergyTransaction.PreparedHour? crossPurchase,
        Action physicalCommit)
    {
        ArgumentNullException.ThrowIfNull(energy);
        ArgumentNullException.ThrowIfNull(purchase);
        ArgumentNullException.ThrowIfNull(physicalCommit);
        try
        {
            physicalCommit();
        }
        catch(Exception exception)
        {
            energy.FailNestedCommit(purchase);
            crossService?.FailNestedCommit(crossPurchase);
            throw new InvalidOperationException(
                "WP23-R3.1-ATOMICITY-HOLD: nested physical commit failed; " +
                "state is terminal and must be recomputed from a fresh frozen year. " +
                "No global rollback is claimed.",exception);
        }
        energy.Commit(purchase);
        crossService?.Commit(crossPurchase);
    }
}
