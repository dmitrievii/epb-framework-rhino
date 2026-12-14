namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>Transient editing session over one existing authoring owner; no persisted shadow equipment graph.</summary>
internal sealed class EquipmentEditTransaction<T> where T:class
{
    private readonly Func<T,T> _copy;
    private readonly Func<T,string> _fingerprint;
    private readonly string _baseline;
    internal T Original {get;}
    internal T Working {get;private set;}
    internal string WorkingFingerprint=>_fingerprint(Working);
    internal bool HasChanges=>WorkingFingerprint!=_baseline;
    internal EquipmentEditTransaction(T original,Func<T,T> copy,Func<T,string> fingerprint)
    {Original=original;_copy=copy;_fingerprint=fingerprint;_baseline=fingerprint(original);Working=copy(original);}
    internal void Edit(Action<T> edit){var candidate=_copy(Working);edit(candidate);Working=candidate;}
    internal void Commit(T current,Action<T> publish)
    {
        if(!ReferenceEquals(current,Original)||_fingerprint(current)!=_baseline)throw new InvalidOperationException("The committed equipment owner changed; reopen the editor before applying this draft.");
        if(HasChanges)publish(_copy(Working));
    }
}
