using System.Collections.ObjectModel;

namespace System.Drawing
{
    public sealed class Bitmap { }
}

namespace GH_IO.Serialization
{
    public interface GH_IWriter
    {
        void SetString(string name, string value);
        void SetInt32(string name, int value);
        void SetDouble(string name, double value);
        void SetBoolean(string name, bool value);
        GH_IWriter CreateChunk(string name);
    }

    public interface GH_IReader
    {
        string GetString(string name);
        int GetInt32(string name);
        double GetDouble(string name);
        bool GetBoolean(string name);
        bool ItemExists(string name);
        GH_IReader? FindChunk(string name);
    }

    public sealed class GH_Chunk : GH_IWriter, GH_IReader
    {
        private readonly Dictionary<string, object> _items = new(StringComparer.Ordinal);
        private readonly Dictionary<string, GH_Chunk> _chunks = new(StringComparer.Ordinal);

        public void SetString(string name, string value) => _items[name] = value;
        public void SetInt32(string name, int value) => _items[name] = value;
        public void SetDouble(string name, double value) => _items[name] = value;
        public void SetBoolean(string name, bool value) => _items[name] = value;
        public GH_IWriter CreateChunk(string name)
        {
            var chunk = new GH_Chunk();
            _chunks[name] = chunk;
            return chunk;
        }
        public string GetString(string name) => _items.TryGetValue(name, out var value) ? (string)value : string.Empty;
        public int GetInt32(string name) => _items.TryGetValue(name, out var value) ? (int)value : 0;
        public double GetDouble(string name) => _items.TryGetValue(name, out var value) ? (double)value : 0;
        public bool GetBoolean(string name) => _items.TryGetValue(name, out var value) && (bool)value;
        public bool ItemExists(string name) => _items.ContainsKey(name) || _chunks.ContainsKey(name);
        public GH_IReader? FindChunk(string name) => _chunks.TryGetValue(name, out var chunk) ? chunk : null;
    }
}

namespace Grasshopper.Kernel.Types
{
    using GH_IO.Serialization;

    public interface IGH_Goo
    {
        bool IsValid { get; }
        string IsValidWhyNot { get; }
        string TypeName { get; }
        string TypeDescription { get; }
        IGH_Goo Duplicate();
        object? ScriptVariable();
        bool CastFrom(object source);
        bool CastTo<Q>(ref Q target);
        bool Write(GH_IWriter writer);
        bool Read(GH_IReader reader);
    }

    public abstract class GH_Goo<T> : IGH_Goo
    {
        protected GH_Goo() { Value = default!; }
        protected GH_Goo(T value) { Value = value; }
        public T Value { get; protected set; }
        public abstract bool IsValid { get; }
        public virtual string IsValidWhyNot => IsValid ? string.Empty : "Invalid value.";
        public abstract string TypeName { get; }
        public abstract string TypeDescription { get; }
        public abstract IGH_Goo Duplicate();
        public virtual object? ScriptVariable() => Value;
        public virtual bool CastFrom(object source) => false;
        public virtual bool CastTo<Q>(ref Q target) => false;
        public virtual bool Write(GH_IWriter writer) => true;
        public virtual bool Read(GH_IReader reader) => true;
        public override string ToString() => Value?.ToString() ?? "Null";
    }
}

namespace Grasshopper.Kernel
{
    using Grasshopper.Kernel.Types;
    using System.Drawing;

    public enum GH_ParamAccess { item, list, tree }
    public enum GH_Exposure { hidden, primary, secondary, tertiary, quarternary, septenary }
    public enum GH_RuntimeMessageLevel { Blank, Remark, Warning, Error }
    public enum GH_GetterResult { success, cancel }
    public enum GH_LoadingInstruction { Proceed, Abort }

    public interface IGH_Param
    {
        string Name { get; set; }
        string NickName { get; set; }
        string Description { get; set; }
        GH_ParamAccess Access { get; set; }
        bool Optional { get; set; }
        IList<IGH_Param> Sources { get; }
        void AddSource(IGH_Param source);
    }

    public interface IGH_PreviewObject
    {
        bool Hidden { get; set; }
    }

    public abstract class GH_Param : IGH_Param, IGH_PreviewObject
    {
        protected GH_Param(string name, string nickname, string description)
        {
            Name = name;
            NickName = nickname;
            Description = description;
        }
        public string Name { get; set; }
        public string NickName { get; set; }
        public string Description { get; set; }
        public GH_ParamAccess Access { get; set; }
        public bool Optional { get; set; }
        public bool Hidden { get; set; }
        public IList<IGH_Param> Sources { get; } = new List<IGH_Param>();
        public void AddSource(IGH_Param source) { if (!Sources.Contains(source)) Sources.Add(source); }
    }

    public sealed class GH_BuiltinParam : GH_Param
    {
        public GH_BuiltinParam(string kind, string name, string nickname, string description) : base(name, nickname, description) => Kind = kind;
        public string Kind { get; }
        // Test-only representation of native Grasshopper PersistentData defaults.
        public object? DefaultValue { get; set; }
    }

    public abstract class GH_PersistentParam<TGoo> : GH_Param where TGoo : class, IGH_Goo
    {
        protected GH_PersistentParam(string name, string nickname, string description, string category, string subcategory)
            : base(name, nickname, description)
        {
            Category = category;
            Subcategory = subcategory;
        }
        public string Category { get; }
        public string Subcategory { get; }
        public virtual GH_Exposure Exposure => GH_Exposure.primary;
        public abstract Guid ComponentGuid { get; }
        protected abstract GH_GetterResult Prompt_Singular(ref TGoo value);
        protected abstract GH_GetterResult Prompt_Plural(ref List<TGoo> values);
    }

    public interface IGH_DataAccess
    {
        bool GetData<T>(int index, ref T data);
        bool GetDataList<T>(int index, List<T> data);
        void SetData(int index, object? data);
        void SetDataList(int index, System.Collections.IEnumerable data);
    }

    public sealed class GH_TestDataAccess : IGH_DataAccess
    {
        public Dictionary<int, object?> Inputs { get; } = new();
        public Dictionary<int, object?> Data { get; } = new();
        public GH_TestDataAccess WithInput(int index, object? value) { Inputs[index] = value; return this; }
        public bool GetData<T>(int index, ref T data)
        {
            if (!Inputs.TryGetValue(index, out var value) || value is null) return false;
            if (value is T typed) { data = typed; return true; }
            try
            {
                if (typeof(T).IsEnum && value is string text && Enum.TryParse(typeof(T), text, true, out var parsed))
                { data = (T)parsed!; return true; }
                data = (T)Convert.ChangeType(value, typeof(T), System.Globalization.CultureInfo.InvariantCulture);
                return true;
            }
            catch { return false; }
        }
        public bool GetDataList<T>(int index, List<T> data)
        {
            if (!Inputs.TryGetValue(index, out var value) || value is null) return false;
            if (value is IEnumerable<T> typed) { data.AddRange(typed); return true; }
            if (value is System.Collections.IEnumerable enumerable)
            {
                var any = false;
                foreach (var item in enumerable)
                {
                    if (item is T cast) { data.Add(cast); any = true; }
                }
                return any;
            }
            if (value is T single) { data.Add(single); return true; }
            return false;
        }
        public void SetData(int index, object? data) => Data[index] = data;
        public void SetDataList(int index, System.Collections.IEnumerable data) => Data[index] = data;
    }

    public sealed class GH_AttributesStub
    {
        public System.Drawing.PointF Pivot { get; set; }
    }

    public sealed class GH_ComponentParamServer
    {
        internal GH_ComponentParamServer(List<IGH_Param> input, List<IGH_Param> output) { Input = input; Output = output; }
        public List<IGH_Param> Input { get; }
        public List<IGH_Param> Output { get; }
    }

    public sealed class GH_Document
    {
        public delegate void GH_ScheduleDelegate(GH_Document document);
        private readonly List<GH_Component> _objects = new();
        public IReadOnlyList<GH_Component> Objects => _objects;
        public bool AddObject(GH_Component component, bool update, int index = int.MaxValue)
        {
            _objects.Add(component);
            component.TestAttachDocument(this);
            return true;
        }
        public void ScheduleSolution(int delay, GH_ScheduleDelegate callback) => callback(this);
    }

    public abstract class GH_Component
    {
        protected sealed class GH_InputParamManager
        {
            private readonly List<IGH_Param> _parameters;
            internal GH_InputParamManager(List<IGH_Param> parameters) => _parameters = parameters;
            public IGH_Param this[int index] => _parameters[index];
            public int AddParameter(IGH_Param parameter, string name, string nickname, string description, GH_ParamAccess access)
            {
                parameter.Name = name; parameter.NickName = nickname; parameter.Description = description; parameter.Access = access;
                _parameters.Add(parameter); return _parameters.Count - 1;
            }
            public int AddGenericParameter(string n, string nn, string d, GH_ParamAccess a) => Add("Generic", n, nn, d, a);
            public int AddTextParameter(string n, string nn, string d, GH_ParamAccess a) => Add("Text", n, nn, d, a);
            public int AddIntegerParameter(string n, string nn, string d, GH_ParamAccess a) => Add("Integer", n, nn, d, a);
            public int AddIntegerParameter(string n, string nn, string d, GH_ParamAccess a, int defaultValue)
            {
                var index=Add("Integer", n, nn, d, a);
                if (_parameters[index] is GH_BuiltinParam param) param.DefaultValue=defaultValue;
                return index;
            }
            public int AddNumberParameter(string n, string nn, string d, GH_ParamAccess a) => Add("Number", n, nn, d, a);
            public int AddBooleanParameter(string n, string nn, string d, GH_ParamAccess a) => Add("Boolean", n, nn, d, a);
            public int AddBrepParameter(string n, string nn, string d, GH_ParamAccess a) => Add("Brep", n, nn, d, a);
            public int AddSurfaceParameter(string n, string nn, string d, GH_ParamAccess a) => Add("Surface", n, nn, d, a);
            private int Add(string kind, string n, string nn, string d, GH_ParamAccess a) => AddParameter(new GH_BuiltinParam(kind, n, nn, d), n, nn, d, a);
        }

        protected sealed class GH_OutputParamManager
        {
            private readonly List<IGH_Param> _parameters;
            internal GH_OutputParamManager(List<IGH_Param> parameters) => _parameters = parameters;
            public IGH_Param this[int index] => _parameters[index];
            public int AddParameter(IGH_Param parameter, string name, string nickname, string description, GH_ParamAccess access)
            {
                parameter.Name = name; parameter.NickName = nickname; parameter.Description = description; parameter.Access = access;
                _parameters.Add(parameter); return _parameters.Count - 1;
            }
            public int AddGenericParameter(string n, string nn, string d, GH_ParamAccess a) => Add("Generic", n, nn, d, a);
            public int AddTextParameter(string n, string nn, string d, GH_ParamAccess a) => Add("Text", n, nn, d, a);
            public int AddIntegerParameter(string n, string nn, string d, GH_ParamAccess a) => Add("Integer", n, nn, d, a);
            public int AddNumberParameter(string n, string nn, string d, GH_ParamAccess a) => Add("Number", n, nn, d, a);
            public int AddBooleanParameter(string n, string nn, string d, GH_ParamAccess a) => Add("Boolean", n, nn, d, a);
            public int AddBrepParameter(string n, string nn, string d, GH_ParamAccess a) => Add("Brep", n, nn, d, a);
            public int AddSurfaceParameter(string n, string nn, string d, GH_ParamAccess a) => Add("Surface", n, nn, d, a);
            private int Add(string kind, string n, string nn, string d, GH_ParamAccess a) => AddParameter(new GH_BuiltinParam(kind, n, nn, d), n, nn, d, a);
        }

        protected GH_Component(string name, string nickname, string description, string category, string subcategory)
        {
            Name = name; NickName = nickname; Description = description; Category = category; SubCategory = subcategory;
            Params = new GH_ComponentParamServer(_inputs, _outputs);
            var inputs = new GH_InputParamManager(_inputs);
            var outputs = new GH_OutputParamManager(_outputs);
            RegisterInputParams(inputs);
            RegisterOutputParams(outputs);
            CreateAttributes();
        }
        private readonly List<IGH_Param> _inputs = new();
        private readonly List<IGH_Param> _outputs = new();
        private GH_Document? _document;
        public ReadOnlyCollection<IGH_Param> InputParams => _inputs.AsReadOnly();
        public ReadOnlyCollection<IGH_Param> OutputParams => _outputs.AsReadOnly();
        public GH_ComponentParamServer Params { get; }
        public GH_AttributesStub? Attributes { get; private set; }
        public string Name { get; }
        public string NickName { get; }
        public string Description { get; }
        public string Category { get; }
        public string SubCategory { get; }
        public abstract Guid ComponentGuid { get; }
        public virtual GH_Exposure Exposure => GH_Exposure.primary;
        protected virtual Bitmap? Icon => null;
        public virtual void CreateAttributes() => Attributes ??= new GH_AttributesStub();
        public virtual void AddedToDocument(GH_Document document) { _document = document; }
        public GH_Document? OnPingDocument() => _document;
        internal void TestAttachDocument(GH_Document document) => AddedToDocument(document);
        protected abstract void RegisterInputParams(GH_InputParamManager pManager);
        protected abstract void RegisterOutputParams(GH_OutputParamManager pManager);
        protected abstract void SolveInstance(IGH_DataAccess da);
        public void TestSolve(IGH_DataAccess dataAccess) => SolveInstance(dataAccess);
        // Match Grasshopper's solution invalidation API for headless authoring tests.
        // The production GH_Component implementation supplies the real method.
        public void ExpireSolution(bool recompute) { }
        protected void AddRuntimeMessage(GH_RuntimeMessageLevel level, string message) { }
    }

    public abstract class GH_TaskCapableComponent<T> : GH_Component
    {
        protected GH_TaskCapableComponent(string name, string nickname, string description, string category, string subcategory)
            : base(name, nickname, description, category, subcategory) { }

        protected bool InPreSolve => false;
        protected CancellationToken CancelToken => CancellationToken.None;
        protected List<Task<T>> TaskList { get; } = new();
        protected bool GetSolveResults(IGH_DataAccess dataAccess, out T result)
        {
            result = default!;
            return false;
        }
    }

    public abstract class GH_AssemblyInfo
    {
        public abstract string Name { get; }
        public virtual Bitmap? Icon => null;
        public virtual string Description => string.Empty;
        public virtual Guid Id => Guid.Empty;
        public virtual string AuthorName => string.Empty;
        public virtual string AuthorContact => string.Empty;
        public virtual string Version => string.Empty;
    }

    public abstract class GH_AssemblyPriority
    {
        public abstract GH_LoadingInstruction PriorityLoad();
    }
}
