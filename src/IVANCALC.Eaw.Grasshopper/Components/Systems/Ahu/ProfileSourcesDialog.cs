#if !GRASSHOPPER_STUBS
using System.Globalization;
using System.Reflection;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using System.Windows.Forms;
using IVANCALC.Eaw.Grasshopper.Runtime;
using A=IVANCALC.Eaw.Grasshopper.Runtime.Generation.ProfileBoundaries;
using V=IVANCALC.Eaw.BuildingIntegration.En16798Part7Method1Expanded;

namespace IVANCALC.Eaw.Grasshopper.Components;

/// <summary>Structured transactional editor of the compact source passport. JSON is the persistence
/// format only; the user edits fields, owned equipment rows and local-hour schedules.</summary>
internal static class ProfileSourcesDialog
{
    private static readonly Dictionary<string,string> Units=new(StringComparer.Ordinal)
    {
        ["GroundHeatExchanger"]="Ground heat exchanger — physical dry-air section",["WallC"]="Prescribed inner-wall temperature [°C]",["UaWattsPerK"]="Effective air-to-wall UA [W/K]",["NightPath"]="Night ventilation — physical bypass path",["NightControl"]="Zone night cooling control",["Available24"]="Night ventilation allowed by local hour",["SupplyM3H"]="Night supply at reference density [m³/h]",["HeatingCriterionC"]="Night lower temperature criterion [°C]",["CoolingCriterionC"]="Night upper temperature criterion [°C]",["VerifiedRecoveryBypass"]="Verified recovery bypass",["VerifiedGroundBypass"]="Verified ground exchanger bypass",
        ["Lux24"]="Repeating task-plane daylight [lx]",["RecoveryControl24"]="Recovery control by local hour",["Open24"]="Window physically open by local hour",["Signals24"]="24 explicit adaptive control signals (local hour order)",["ThermalTransmittanceWattsPerSquareMetreKelvin"]="State U [W/(m²·K)]",["TotalSolarEnergyTransmittance"]="State g [0–1]",["DaylightTransmittance"]="State visible transmittance [0–1]",["MinimumSupplyM3H"]="Minimum supply [m³/h]",["InitialHumidityKgKg"]="Initial humidity [kg/kg dry air]",["SiteWindMultiplier"]="Site wind multiplier [–]",
        ["MinimumOutdoorFraction"]="Minimum outdoor fraction [0–1]",["OutdoorCo2Ppm"]="Outdoor CO₂ [ppm]",["PressurePa"]="Atmospheric pressure [Pa]",["Co2ReferenceDensityKgM3"]="CO₂ reference density [kg/m³]",
        ["SensibleRecoveryEfficiency"]="Sensible recovery [0–1]",["MoistureRecoveryEfficiency"]="Moisture recovery [0–1]",["RecoveryTemperatureLimitC"]="Recovery temperature limit [°C]",["RecoveryAuxiliaryKw"]="Recovery auxiliaries [kW]",["ControlKw"]="Control power [kW]",
        ["VerifiedFrostBypass"]="Verified frost bypass",["VerifiedNoInterzoneAirflow"]="Verified absence of interzone airflow",
        ["ReferenceDensityKgM3"]="Reference dry-air density [kg/m³]",["ReferenceOutdoorTemperatureK"]="Reference outdoor temperature [K]",["OutdoorTemperatureK"]="Template outdoor temperature [K]",["ZoneTemperatureK"]="Template zone temperature [K]",["OutdoorDensityKgM3"]="Template outdoor density [kg/m³]",["ZoneDensityKgM3"]="Template zone density [kg/m³]",["SiteWindSpeedMS"]="Template wind speed [m/s]",
        ["BracketLowerPa"]="Pressure bracket lower [Pa]",["BracketUpperPa"]="Pressure bracket upper [Pa]",["MassToleranceKgH"]="Mass tolerance [kg/h]",["PressureTolerancePa"]="Pressure tolerance [Pa]",["GravityMS2"]="Gravity [m/s²]",
        ["HeightM"]="Path height [m]",["MidHeightM"]="Window mid-height [m]",["FreeOpeningHeightM"]="Free opening height [m]",["CoefficientM3HPerPaPowN"]="Flow coefficient [m³/(h·Paⁿ)]",["WindCp"]="Wind pressure coefficient [–]",["Exponent"]="Pressure exponent [–]",
        ["ConstantLightFactor"]="Constant-light factor [0–1]",["DaylightFactor"]="Daylight factor [0–1]",["ControlStandbyW"]="Control standby [W]",["EmergencyStandbyW"]="Emergency standby [W]",["EmergencyChargeHours24"]="Emergency charge fraction by hour [0–1]",["OperationHeatFraction"]="Operating heat fraction [0–1]",["StandbyHeatFraction"]="Standby heat fraction [0–1]",["RadiantFraction"]="Radiant fraction [0–1]",
        ["CoolingClothing24"]="Use cooling clothing by hour",["VelocityMS24"]="Air speed by hour [m/s]",["VapourPressurePa24"]="Independent vapour pressure by hour [Pa] (leave absent for coupled AHU)",["DailyDrawFractions24"]="DHW draw fraction by hour [0–1]",["ColdCelsius"]="Cold water [°C]",["TapCelsius"]="Tap water [°C]",["Evidence"]="Source evidence (MODEL: or MEASURED:)",["Source"]="Source evidence (MODEL: or MEASURED:)"
    };
    private static string Caption(string name)=>Units.TryGetValue(name,out var label)?label:string.Concat(name.Select((c,i)=>i>0&&char.IsUpper(c)&&char.IsLower(name[i-1])?" "+c:c.ToString()));
    private static Type? Element(Type type)=>type.IsGenericType&&type.GetGenericTypeDefinition()==typeof(IReadOnlyList<>)?type.GetGenericArguments()[0]:null;
    private static bool Scalar(Type t)=>Nullable.GetUnderlyingType(t) is Type u?Scalar(u):t==typeof(string)||t==typeof(double)||t==typeof(int)||t==typeof(bool)||t.IsEnum;
    private static string Text(JsonNode? n,Type t)=>Nullable.GetUnderlyingType(t) is Type u?Text(n,u):n is null?"":t==typeof(string)?n.GetValue<string>():t.IsEnum?Enum.GetName(t,n.GetValue<int>())??n.ToJsonString():n.ToJsonString();
    private static JsonNode? Value(string text,Type t)
    {
        text=text.Trim();if(text.Length==0)return null;t=Nullable.GetUnderlyingType(t)??t;
        if(t==typeof(string))return JsonValue.Create(text);
        if(t==typeof(bool))return JsonValue.Create(bool.Parse(text));
        if(t==typeof(int))return JsonValue.Create(int.Parse(text,CultureInfo.InvariantCulture));
        if(t.IsEnum)return JsonValue.Create(Convert.ToInt32(Enum.Parse(t,text)));
        var d=double.Parse(text,CultureInfo.InvariantCulture);if(!double.IsFinite(d))throw new FormatException("A finite numeric value is required.");return JsonValue.Create(d);
    }
    private static string[]? Choices(ZoneManagerComponent owner,string field,Type t)=>Nullable.GetUnderlyingType(t) is Type u?Choices(owner,field,u):t==typeof(bool)?new[]{"true","false"}:t.IsEnum?Enum.GetNames(t):field is "ZoneId" or "ZoneIds"?owner.EnvironmentZoneChoices():field=="AhuId"?owner.EnvironmentAhuChoices():field=="TankId"?owner.ProfileCylinderChoices():field=="DayMode"?new[]{"DA","NI","AUTO"}:field=="HcMode"?new[]{"HE","NE","CO"}:field=="RadMode"?new[]{"RL","RH","RX","AUTO"}:field=="OccupancyMode"?new[]{"OCC-AW","OCC-SLP","UNOCC"}:field=="GlareMode"?new[]{"GN","GY","GX","AUTO"}:field=="DaylightMode"?new[]{"LN","LL","LX"}:null;
    private static Control Input(string initial,string[]? choices)
    {
        if(choices is null)return new TextBox{Text=initial,Dock=DockStyle.Fill};
        var c=new ComboBox{Dock=DockStyle.Fill,DropDownStyle=ComboBoxStyle.DropDownList};c.Items.Add("");foreach(var v in choices.Distinct())c.Items.Add(v);if(!c.Items.Contains(initial))c.Items.Add(initial);c.SelectedItem=initial;return c;
    }
    private static string Summary(JsonNode? node)=>node is null?"Not declared":node is JsonArray a?$"{a.Count} entries":node is JsonObject o?string.Join(" · ",new[]{"AhuId","ZoneId","TankId","Id"}.Where(k=>o[k] is not null).Select(k=>o[k]!.GetValue<string>()).DefaultIfEmpty("Defined")):node.ToJsonString();
    private static Form Dialog(string title,int width=840,int height=650)=>new(){Text=title,Width=width,Height=height,StartPosition=FormStartPosition.CenterParent,MinimizeBox=false};
    private static FlowLayoutPanel Actions(Form form,Action apply)
    {
        var bottom=new FlowLayoutPanel{Dock=DockStyle.Bottom,Height=45,FlowDirection=FlowDirection.RightToLeft};var cancel=new Button{Text="Cancel",DialogResult=DialogResult.Cancel,Width=100};var ok=new Button{Text="Apply",Width=100};
        ok.Click+=(_,_)=>{try{apply();form.DialogResult=DialogResult.OK;form.Close();}catch(Exception e) when(e is InvalidOperationException or ArgumentException or FormatException or OverflowException or NotSupportedException or System.Text.Json.JsonException){MessageBox.Show(form,e.Message,"Source validation",MessageBoxButtons.OK,MessageBoxIcon.Warning);}};
        bottom.Controls.Add(cancel);bottom.Controls.Add(ok);form.CancelButton=cancel;return bottom;
    }
    public static void Edit(ZoneManagerComponent owner)
    {
        var original=A.Parse(owner.PhysicalProfileSourcesText);var root=original is null?new JsonObject():JsonNode.Parse(A.Save(original))!.AsObject();
        if(EditObject(owner,typeof(A.Passport),root,"Zone Manager — hourly physical sources",null,edited=>owner.SetProfileSources(edited.ToJsonString())) is null)return;
    }
    internal static void EditDraft(ZoneManagerComponent owner,string? text,string? selected,Action<string> apply,string[] ahuChoices)
    {
        var root=JsonNode.Parse(text??"{}")!.AsObject();
        if(selected is null){EditObject(owner,typeof(A.Passport),root,"Building — complete source roster",null,edited=>apply(edited.ToJsonString()),ahuChoices);return;}
        var row=(root["Air"] as JsonArray)?.SingleOrDefault(x=>x?["AhuId"]?.GetValue<string>()==selected)?.AsObject();
        if(row is null)throw new InvalidOperationException("Create the complete air source roster first; then edit individual units.");
        EditObject(owner,typeof(A.AirUnit),row,"AHU "+selected+" — physical air source and sections",null,edited=>apply(IVANCALC.Eaw.Grasshopper.Runtime.AhuWorkspace.ReplaceProfile(text,selected,edited)),ahuChoices);
    }
    private static JsonObject? EditObject(ZoneManagerComponent owner,Type type,JsonObject initial,string title,IWin32Window? parent,Action<JsonObject>? commit=null,string[]? ahuChoices=null)
    {
        using var form=Dialog(title);var table=new TableLayoutPanel{Dock=DockStyle.Fill,AutoScroll=true,ColumnCount=2,AutoSize=false};table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,49));table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,51));
        var fields=new List<(PropertyInfo Property,Func<JsonNode?> Read)>();int row=0;
        foreach(var p in type.GetProperties(BindingFlags.Instance|BindingFlags.Public))
        {
            // These fields have fixed meaning in the E5C2 compact contract, not editable physical parameters.
            if(type==typeof(V.Input)&&p.Name is "Scenario" or "Hour" or "ZoneId" or "PrescribedPaths")continue;
            var label=new Label{Text=Caption(p.Name),Dock=DockStyle.Fill,AutoSize=true};table.RowStyles.Add(new RowStyle(SizeType.AutoSize));table.Controls.Add(label,0,row);
            var t=p.PropertyType;var current=initial[p.Name]?.DeepClone();
            if(Scalar(t))
            {
                var choices=p.Name=="AhuId"&&ahuChoices is not null?ahuChoices:Choices(owner,p.Name,t);
                if(p.Name=="GeneratorId"&&(type==typeof(AhuSourceRegistry.HeatingSection)||type==typeof(AhuSourceRegistry.CoolingSection))){var candidates=owner.AhuGeneratorChoices(type==typeof(AhuSourceRegistry.HeatingSection));if(candidates.Length>0)choices=candidates;}
                var c=Input(Text(current,t),choices);table.Controls.Add(c,1,row);fields.Add((p,()=>Value(c.Text,t)));
            }
            else
            {
                var pane=new FlowLayoutPanel{Dock=DockStyle.Fill,AutoSize=true,WrapContents=false};var edit=new Button{Text="Edit…",AutoSize=true};var clear=new Button{Text="Clear",AutoSize=true};var status=new Label{Text=Summary(current),AutoSize=true,Padding=new Padding(0,7,0,0)};
                edit.Click+=(_,_)=>{JsonNode? next=Element(t) is Type el?EditList(owner,p.Name,el,current as JsonArray??new JsonArray(),form,ahuChoices):EditObject(owner,t,current as JsonObject??new JsonObject(),Caption(p.Name),form,null,ahuChoices);if(next is not null){current=next;status.Text=Summary(current);}};
                clear.Click+=(_,_)=>{current=null;status.Text=Summary(current);};pane.Controls.Add(edit);pane.Controls.Add(clear);pane.Controls.Add(status);table.Controls.Add(pane,1,row);fields.Add((p,()=>current?.DeepClone()));
            }
            row++;
        }
        JsonObject? result=null;var bottom=Actions(form,()=>{
            var next=new JsonObject();foreach(var f in fields){var value=f.Read();if(value is null&&f.Property.GetCustomAttribute<JsonRequiredAttribute>() is not null&&f.Property.Name!="VapourPressurePa24")throw new InvalidOperationException("Required field: "+Caption(f.Property.Name));if(value is not null||f.Property.GetCustomAttribute<JsonRequiredAttribute>() is not null)next[f.Property.Name]=value;}
            if(type==typeof(A.AirZone)&&next["ExteriorTemplate"] is JsonObject ext){ext["ZoneId"]=next["ZoneId"]?.DeepClone();ext["Scenario"]="SITE";ext["Hour"]=0;ext["PrescribedPaths"]=new JsonArray();}
            if(type==typeof(V.Input)){foreach(var p in fields.Where(f=>f.Property.Name!="GravityMS2"))if(next[p.Property.Name] is null)throw new InvalidOperationException("Required exterior field: "+Caption(p.Property.Name));if(next["GravityMS2"] is null)next.Remove("GravityMS2");}
            commit?.Invoke(next);result=next;
        });
        var note=new Label{Text=type==typeof(A.Passport)?"Edit each applicable source family. Clear a family to leave its independent input route available. Apply validates all changes together.":"Explicit physical values only. Numbers use a decimal point. No missing equipment or source values are inferred.",Dock=DockStyle.Top,Height=42};form.Controls.Add(table);form.Controls.Add(note);form.Controls.Add(bottom);form.ShowDialog(parent);return result;
    }
    private static JsonArray? EditList(ZoneManagerComponent owner,string field,Type element,JsonArray original,IWin32Window parent,string[]? ahuChoices=null)
    {
        using var form=Dialog(Caption(field),720,620);var draft=(JsonArray)original.DeepClone();JsonArray? result=null;
        if(Scalar(element))
        {
            var grid=new DataGridView{Dock=DockStyle.Fill,AllowUserToAddRows=!field.EndsWith("24",StringComparison.Ordinal),AllowUserToDeleteRows=!field.EndsWith("24",StringComparison.Ordinal),RowHeadersWidth=80};var choices=Choices(owner,field,element);DataGridViewColumn col;
            if(choices is null)col=new DataGridViewTextBoxColumn();else{var c=new DataGridViewComboBoxColumn();foreach(var x in choices)c.Items.Add(x);foreach(var x in draft.Select(x=>Text(x,element)).Where(x=>!c.Items.Contains(x)))c.Items.Add(x);col=c;}col.HeaderText=Caption(field);col.AutoSizeMode=DataGridViewAutoSizeColumnMode.Fill;grid.Columns.Add(col);
            var daily=field.EndsWith("24",StringComparison.Ordinal);for(int i=0;i<(daily?24:draft.Count);i++){int index=grid.Rows.Add();grid.Rows[index].HeaderCell.Value=daily?$"{i:00}:00":(i+1).ToString();if(i<draft.Count)grid.Rows[index].Cells[0].Value=Text(draft[i],element);}
            form.Controls.Add(grid);form.Controls.Add(Actions(form,()=>{grid.EndEdit();var arr=new JsonArray();foreach(DataGridViewRow r in grid.Rows){if(r.IsNewRow)continue;var val=Value(Convert.ToString(r.Cells[0].Value)??"",element);if(val is null)throw new InvalidOperationException("Fill every listed value or cancel the edit.");arr.Add(val);}result=arr;}));
        }
        else
        {
            var list=new ListBox{Dock=DockStyle.Fill};void Refresh(){list.Items.Clear();for(int i=0;i<draft.Count;i++)list.Items.Add((field.EndsWith("24",StringComparison.Ordinal)?$"{i:00}:00 · ":"")+Summary(draft[i]));}Refresh();var controls=new FlowLayoutPanel{Dock=DockStyle.Top,Height=40};var add=new Button{Text="Add"};var edit=new Button{Text="Edit"};var remove=new Button{Text="Remove"};
            add.Click+=(_,_)=>{var n=EditObject(owner,element,new JsonObject(),Caption(element.Name),form,null,ahuChoices);if(n is not null){draft.Add(n);Refresh();}};
            edit.Click+=(_,_)=>{var i=list.SelectedIndex;if(i<0)return;var n=EditObject(owner,element,draft[i]!.AsObject(),Caption(element.Name),form,null,ahuChoices);if(n is not null){draft[i]=n;Refresh();}};
            remove.Click+=(_,_)=>{if(list.SelectedIndex>=0){draft.RemoveAt(list.SelectedIndex);Refresh();}};controls.Controls.Add(add);controls.Controls.Add(edit);controls.Controls.Add(remove);form.Controls.Add(list);form.Controls.Add(controls);form.Controls.Add(Actions(form,()=>result=draft));
        }
        form.ShowDialog(parent);return result;
    }
}
#endif
