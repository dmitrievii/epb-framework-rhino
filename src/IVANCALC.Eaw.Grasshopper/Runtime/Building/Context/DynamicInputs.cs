using System.Reflection;
using Grasshopper.Kernel;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

public enum EawDynamicInputKind
{
    Text,
    Integer,
    Number,
    Boolean,
    Generic,
}

public sealed record EawDynamicInputSpec(
    string Name,
    string NickName,
    string Description,
    GH_ParamAccess Access,
    EawDynamicInputKind Kind,
    bool Optional = true);

/// <summary>
/// Native Grasshopper parameter-schema synchronizer for genuinely mode-dependent components.
/// Stub builds keep their deterministic registration schema; Rhino/Grasshopper builds physically
/// add/remove the mode-specific parameters instead of merely toggling a Hidden flag.
/// </summary>
public static class DynamicInputs
{
    public static int IndexOf(GH_Component component, string name)
    {
        for (var i = 0; i < component.Params.Input.Count; i++)
            if (string.Equals(component.Params.Input[i].Name, name, StringComparison.Ordinal)) return i;
        return -1;
    }

    public static IReadOnlyList<string> Names(GH_Component component) =>
        component.Params.Input.Select(x => x.Name).ToArray();

    public static bool Matches(GH_Component component, IReadOnlyList<EawDynamicInputSpec> desired) =>
        component.Params.Input.Select(x => x.Name).SequenceEqual(desired.Select(x => x.Name), StringComparer.Ordinal);

    /// <summary>
    /// Returns true when the current native parameter schema already matches the requested mode.
    /// When it does not, schedules one safe document mutation and returns false so SolveInstance
    /// can stop before reading stale slot indices.
    /// </summary>
    public static bool Ensure(
        GH_Component component,
        IReadOnlyList<EawDynamicInputSpec> desired,
        Action<GH_Document>? afterSync = null)
    {
#if GRASSHOPPER_STUBS
        return true;
#else
        if (Matches(component, desired)) return true;
        var document = component.OnPingDocument();
        if (document is null) return false;
        document.ScheduleSolution(1, _ =>
        {
            SyncNow(component, desired);
            afterSync?.Invoke(document);
            component.ExpireSolution(true);
        });
        return false;
#endif
    }

#if !GRASSHOPPER_STUBS
    private static void SyncNow(GH_Component component, IReadOnlyList<EawDynamicInputSpec> desired)
    {
        var desiredNames = desired.Select(x => x.Name).ToHashSet(StringComparer.Ordinal);
        var current = component.Params.Input.ToArray();

        // Remove only parameters that are not part of the requested mode. Shared parameters keep
        // their object identity and therefore their wires/value-list sources.
        foreach (var parameter in current.Where(x => !desiredNames.Contains(x.Name)).Reverse())
            Unregister(component, parameter);

        for (var targetIndex = 0; targetIndex < desired.Count; targetIndex++)
        {
            var spec = desired[targetIndex];
            var existingIndex = IndexOf(component, spec.Name);
            if (existingIndex >= 0)
            {
                Configure(component.Params.Input[existingIndex], spec);
                // With the supported schemas, shared parameters remain in correct order after the
                // mode-only tail/middle removals. If this invariant changes, fail loudly rather
                // than silently rewiring user definitions.
                if (existingIndex != targetIndex)
                    throw new InvalidOperationException($"Dynamic input order invariant failed for '{spec.Name}': current={existingIndex}, expected={targetIndex}.");
                continue;
            }

            var created = CreateParameter(component, spec);
            Register(component, created, targetIndex);
        }

        InvokeNoArg(component.Params, "OnParametersChanged");
        component.Attributes?.ExpireLayout();
    }

    private static IGH_Param CreateParameter(GH_Component component, EawDynamicInputSpec spec)
    {
        var assembly = typeof(GH_Component).Assembly;
        var typeName = spec.Kind switch
        {
            EawDynamicInputKind.Text => "Grasshopper.Kernel.Parameters.Param_String",
            EawDynamicInputKind.Integer => "Grasshopper.Kernel.Parameters.Param_Integer",
            EawDynamicInputKind.Number => "Grasshopper.Kernel.Parameters.Param_Number",
            EawDynamicInputKind.Boolean => "Grasshopper.Kernel.Parameters.Param_Boolean",
            EawDynamicInputKind.Generic => "Grasshopper.Kernel.Parameters.Param_GenericObject",
            _ => throw new ArgumentOutOfRangeException(nameof(spec.Kind)),
        };
        var type = assembly.GetType(typeName, throwOnError: false)
            ?? throw new InvalidOperationException($"Grasshopper parameter type '{typeName}' is unavailable.");
        if (Activator.CreateInstance(type) is not IGH_Param parameter)
            throw new InvalidOperationException($"Cannot instantiate Grasshopper parameter '{typeName}'.");
        Configure(parameter, spec);
        return parameter;
    }

    private static void Configure(IGH_Param parameter, EawDynamicInputSpec spec)
    {
        SetProperty(parameter, "Name", spec.Name);
        SetProperty(parameter, "NickName", spec.NickName);
        SetProperty(parameter, "Description", spec.Description);
        SetProperty(parameter, "Access", spec.Access);
        SetProperty(parameter, "Optional", spec.Optional);
    }

    private static void Register(GH_Component component, IGH_Param parameter, int index)
    {
        var method = component.Params.GetType().GetMethods(BindingFlags.Instance | BindingFlags.Public)
            .FirstOrDefault(x => x.Name == "RegisterInputParam" && x.GetParameters().Length == 2);
        if (method is null) throw new MissingMethodException(component.Params.GetType().FullName, "RegisterInputParam(IGH_Param,int)");
        method.Invoke(component.Params, new object[] { parameter, index });
    }

    private static void Unregister(GH_Component component, IGH_Param parameter)
    {
        var methods = component.Params.GetType().GetMethods(BindingFlags.Instance | BindingFlags.Public)
            .Where(x => x.Name == "UnregisterInputParameter").ToArray();
        var withIsolation = methods.FirstOrDefault(x => x.GetParameters().Length == 2);
        if (withIsolation is not null)
        {
            withIsolation.Invoke(component.Params, new object[] { parameter, true });
            return;
        }
        var simple = methods.FirstOrDefault(x => x.GetParameters().Length == 1)
            ?? throw new MissingMethodException(component.Params.GetType().FullName, "UnregisterInputParameter");
        simple.Invoke(component.Params, new object[] { parameter });
    }

    private static void InvokeNoArg(object target, string name)
    {
        target.GetType().GetMethod(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, Type.EmptyTypes, null)?.Invoke(target, null);
    }

    private static void SetProperty(object target, string name, object? value)
    {
        var property = target.GetType().GetProperty(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        if (property?.CanWrite == true) property.SetValue(target, value);
    }
#endif
}
