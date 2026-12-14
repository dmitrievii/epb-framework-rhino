#if !GRASSHOPPER_STUBS
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Windows.Forms;
using H=IVANCALC.Eaw.BuildingIntegration.En16798Part51NativeAhuAuthoring;
using J=IVANCALC.Eaw.BuildingIntegration.En16798Part51AirNetwork;

namespace IVANCALC.Eaw.Grasshopper.Components;

/// <summary>Native graphical editing over the already-qualified inventory parsers.
/// Every Apply is all-or-nothing. Graph coefficients and IDs are explicit.</summary>
internal static class PhysicalInventoryDialog
{
    private sealed record Field(string Label,string[]? Choices=null);
    private static DataGridView Grid(IEnumerable<Field> fields)
    {
        var g=new DataGridView{Dock=DockStyle.Fill,AllowUserToAddRows=true,AllowUserToDeleteRows=true,SelectionMode=DataGridViewSelectionMode.RowHeaderSelect,AutoSizeRowsMode=DataGridViewAutoSizeRowsMode.AllCells};
        foreach(var f in fields){DataGridViewColumn c;if(f.Choices is null)c=new DataGridViewTextBoxColumn();else{var combo=new DataGridViewComboBoxColumn();combo.Items.Add("");foreach(var x in f.Choices.Distinct())combo.Items.Add(x);c=combo;}c.HeaderText=f.Label;c.Width=160;g.Columns.Add(c);}return g;
    }
    private static void Add(DataGridView grid,params string[] row)
    {
        var n=grid.Rows.Add();for(int i=0;i<row.Length;i++){if(grid.Columns[i] is DataGridViewComboBoxColumn c&&!c.Items.Contains(row[i]))c.Items.Add(row[i]);grid.Rows[n].Cells[i].Value=row[i];}
    }
    private static string[][] Rows(DataGridView g)
    {
        if(!g.EndEdit())throw new InvalidOperationException("Finish editing the active cell first.");
        return g.Rows.Cast<DataGridViewRow>().Where(r=>!r.IsNewRow).Select(r=>r.Cells.Cast<DataGridViewCell>().Select(c=>Convert.ToString(c.Value,CultureInfo.InvariantCulture)?.Trim()??"").ToArray()).Where(r=>r.Any(x=>x.Length>0)).ToArray();
    }
    private static string Num(double n)=>n.ToString("R",CultureInfo.InvariantCulture);
    private static double N(string s)=>double.Parse(s,CultureInfo.InvariantCulture);
    private static Form Window(string title)=>new(){Text=title,Width=1230,Height=660,StartPosition=FormStartPosition.CenterScreen};
    private static void Show(Form form,Control content,string help,Action apply)
    {
        var bottom=new FlowLayoutPanel{Dock=DockStyle.Bottom,Height=45,FlowDirection=FlowDirection.RightToLeft};var cancel=new Button{Text="Cancel",DialogResult=DialogResult.Cancel,Width=100};var ok=new Button{Text="Apply",Width=100};bottom.Controls.Add(cancel);bottom.Controls.Add(ok);
        ok.Click+=(_,_)=>{try{apply();form.DialogResult=DialogResult.OK;form.Close();}catch(Exception ex) when(ex is InvalidOperationException or ArgumentException or FormatException or OverflowException or JsonException){MessageBox.Show(form,ex.Message,"Physical inventory validation",MessageBoxButtons.OK,MessageBoxIcon.Warning);}};
        form.Controls.Add(content);form.Controls.Add(new Label{Text=help,Dock=DockStyle.Top,Height=48});form.Controls.Add(bottom);form.CancelButton=cancel;form.ShowDialog();
    }
    public static void EditAhu(ZoneManagerComponent owner,string? current,Action<string?>? save=null,string? selectedAhu=null)
    {
        string[] b={"true","false"};
        var fields=new Field[]{new("AHU ID"),new("Equipment evidence"),new("Served zones — double click to select"),new("Air density [kg/m³]"),new("Air cp [kWh/(kg·K)]"),new("Evaporation [kWh/kg]"),new("Supply pressure [Pa]"),new("Extract pressure [Pa]"),new("Supply efficiency [0–1]"),new("Extract efficiency [0–1]"),new("Fan heat to air [0–1]"),new("Minimum outdoor fraction"),new("Verified mixing plenum",b),new("Demand controller",new[]{"SOURCE_VERIFIED","CO2_HYSTERESIS"}),new("CO₂ enable [ppm]"),new("CO₂ disable [ppm]"),new("Demand outdoor fraction"),new("Frost threshold [°C]"),new("Frost strategy",new[]{"SOURCE_VERIFIED","VERIFIED_BYPASS"}),new("Control evidence"),new("Verified recovery drain",b),new("Ice degradation [1/kg]"),new("Defrost trigger [kg]"),new("Ice limit [kg]"),new("Electric defrost [kW]"),new("Frost evidence")};
        using var form=Window("Zone Manager — Physical AHU equipment");var grid=Grid(fields);
        foreach(var line in (current??"").Split(';',StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries))
            if(selectedAhu is null||line.Split('|')[0].Trim()==selectedAhu)Add(grid,line.Split('|',StringSplitOptions.TrimEntries));
        if(selectedAhu is not null){grid.AllowUserToAddRows=false;grid.AllowUserToDeleteRows=false;for(int i=0;i<3;i++)grid.Columns[i].ReadOnly=true;form.Text+=" — "+selectedAhu;}
        grid.CellDoubleClick+=(_,e)=>{
            if(selectedAhu is not null||e.RowIndex<0||e.ColumnIndex!=2)return;
            var cell=grid.Rows[e.RowIndex].Cells[2];var selected=(Convert.ToString(cell.Value)??"").Split(',',StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries).ToHashSet(StringComparer.Ordinal);
            using var picker=new Form{Text="Select AHU served zones",Width=460,Height=540,StartPosition=FormStartPosition.CenterParent};
            var list=new CheckedListBox{Dock=DockStyle.Fill,CheckOnClick=true};foreach(var z in owner.EnvironmentZoneChoices())list.Items.Add(z,selected.Contains(z));
            var ok=new Button{Text="Apply",Dock=DockStyle.Bottom,DialogResult=DialogResult.OK};picker.Controls.Add(list);picker.Controls.Add(ok);picker.AcceptButton=ok;if(picker.ShowDialog(form)==DialogResult.OK)cell.Value=string.Join(",",list.CheckedItems.Cast<string>());
        };
        Show(form,grid,"One row per physical AHU. All 20 base fields are explicit. Leave recovery drain/frost fields blank to preserve legacy mode; verified drain is required for predictive frost.",()=>{
            var lines=Rows(grid).Select(r=>{int last=Array.FindLastIndex(r,x=>x.Length>0);return string.Join("|",r.Take(last+1));});var text=string.Join(";",lines);if(selectedAhu is not null)text=IVANCALC.Eaw.Grasshopper.Runtime.AhuWorkspace.ReplacePhysicalRow(current,selectedAhu,text);(save??new Action<string?>(owner.SetNativeAhuInventory))(text);});
    }
    public static void EditCo2(ZoneManagerComponent owner,string? current,Action<string?>? save=null)
    {
        using var form=Window("Zone Manager — Physical CO₂ air mass");var grid=Grid(new Field[]{new("Zone ID",owner.EnvironmentZoneChoices()),new("Volume [m³]"),new("Dry-air density [kg/m³]"),new("Initial CO₂ [ppm]"),new("Source evidence")});
        foreach(var line in (current??"").Split(';',StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries))Add(grid,line.Split('|',StringSplitOptions.TrimEntries));
        Show(form,grid,"One source-backed zone mass per zone. This is not an hourly CO₂ emissions profile.",()=>(save??new Action<string?>(owner.SetNativeCo2ZoneInventory))(string.Join(";",Rows(grid).Select(r=>string.Join("|",r)))));
    }
    public static void EditPumpPassports(ZoneManagerComponent owner)
    {
        using var form=Window("Zone Manager — Physical pump and hydraulic passports");
        var tabs=new TabControl{Dock=DockStyle.Fill};
        var pump=Grid(new Field[]{new("Pump ID"),new("Canonical equipment ID"),new("Circuits — double click to select"),new("Services (Heating,Cooling,Dhw)"),new("Installation zone",owner.EnvironmentZoneChoices()),new("Design flow [m³/s]"),new("Design pressure [Pa]"),new("Rated electricity [kW]"),new("Motor heat location",new[]{"FLUID","ZONE","AMBIENT","SOURCE_EXPLICIT"}),new("Native component path"),new("Device identity evidence"),new("Frozen topology evidence")});
        var control=Grid(new Field[]{new("Pump ID"),new("Expenditure factor [≥1]"),new("Normative coefficient evidence"),new("Network curve evidence"),new("Motor loss destination",new[]{"FLUID","ZONE","AMBIENT"}),new("Control law",new[]{"VARIABLE_SPEED_QUADRATIC_FULL_HOUR_WHEN_DEMANDED"}),new("Frozen topology evidence")});
        var fluid=Grid(new Field[]{new("Pump ID"),new("Circuit ID",owner.PumpCircuitChoices()),new("Design ΔT [K]"),new("Density [kg/m³]"),new("Specific heat [J/(kg·K)]"),new("Circuit physics evidence")});
        var routing=Grid(new Field[]{new("Pump ID"),new("Network mixing evidence"),new("Motor zone circuit ID",owner.PumpCircuitChoices())});
        static string[][] Read(string? text)=>(text??"").Split(';',StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries).Select(x=>x.Split('|',StringSplitOptions.TrimEntries)).ToArray();
        foreach(var r in Read(owner.PumpInventoryText))Add(pump,r);
        foreach(var r in Read(owner.HydraulicInventoryText)){if(r[0]=="PUMP")Add(control,r.Skip(1).ToArray());else if(r[0]=="CIRCUIT")Add(fluid,r.Skip(1).ToArray());}
        foreach(var r in Read(owner.PumpRoutingText))Add(routing,r);
        pump.Columns[1].ReadOnly=true;
        pump.CellValueChanged+=(_,e)=>{if(e.RowIndex<0||e.ColumnIndex!=0)return;var row=pump.Rows[e.RowIndex];var id=Convert.ToString(row.Cells[0].Value);row.Cells[1].Value=string.IsNullOrWhiteSpace(id)?"":"HYDRAULIC_PUMP:"+id;};
        pump.CellDoubleClick+=(_,e)=>{
            if(e.RowIndex<0||e.ColumnIndex!=2)return;
            var cell=pump.Rows[e.RowIndex].Cells[2];var selected=(Convert.ToString(cell.Value)??"").Split(',',StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries).ToHashSet(StringComparer.Ordinal);
            using var picker=new Form{Text="Select connected circuits",Width=460,Height=540,StartPosition=FormStartPosition.CenterParent};
            var list=new CheckedListBox{Dock=DockStyle.Fill,CheckOnClick=true};foreach(var id in owner.PumpCircuitChoices().Concat(selected).Distinct(StringComparer.Ordinal))list.Items.Add(id,selected.Contains(id));
            var ok=new Button{Text="Apply",Dock=DockStyle.Bottom,DialogResult=DialogResult.OK};picker.Controls.Add(list);picker.Controls.Add(ok);picker.AcceptButton=ok;if(picker.ShowDialog(form)==DialogResult.OK)cell.Value=string.Join(",",list.CheckedItems.Cast<string>());
        };
        void Tab(string title,Control c){var page=new TabPage(title);page.Controls.Add(c);tabs.TabPages.Add(page);}
        Tab("Pump rating and ownership",pump);Tab("Hydraulic control",control);Tab("Circuit fluid properties",fluid);Tab("Heat routing",routing);
        static string JoinRows(IEnumerable<string[]> rows)=>string.Join(";",rows.Select(r=>{if(r.Any(x=>x.Contains('|')||x.Contains(';')))throw new InvalidOperationException("Passport fields cannot contain | or ;.");return string.Join("|",r);}));
        Show(form,tabs,"Apply validates all four tabs together. One physical pump owner; independent source evidence is required. Clear all rows together to remove the inventory.",()=>owner.SetPumpPassports(JoinRows(Rows(pump)),JoinRows(Rows(control).Select(r=>new[]{"PUMP"}.Concat(r).ToArray()).Concat(Rows(fluid).Select(r=>new[]{"CIRCUIT"}.Concat(r).ToArray()))),JoinRows(Rows(routing))));
    }
    public static void EditNetworks(ZoneManagerComponent owner,string? current,string? ahuText,string? selectedAhu=null,Action<string?>? save=null,bool editZoneTopology=false)
    {
        var ahus=H.ParseZoneManager(ahuText);var old=J.ParseZoneManagerInventory(current);
        // Never silently drop existing orphan graphs: show their original IDs so that the user can explicitly remove them.
        var ids=ahus.Select(a=>a.Plant.AhuId).Concat(old.Select(a=>a.AhuId)).Distinct(StringComparer.Ordinal).ToArray();
        if(ids.Length==0){MessageBox.Show("Author an AHU before creating its pressure graph.");return;}
        using var form=Window("Zone Manager — AHU pressure networks");var tabs=new TabControl{Dock=DockStyle.Fill};var reads=new List<Func<J.FrozenNetwork?>>();
        foreach(var id in ids)
        {
            var saved=old.SingleOrDefault(n=>n.AhuId==id);var plant=ahus.SingleOrDefault(a=>a.Plant.AhuId==id)?.Plant;
            var page=new TabPage(id);var inner=new TabControl{Dock=DockStyle.Fill};
            var enabled=new CheckBox{Text="Declare this pressure graph",Checked=saved is not null,Dock=DockStyle.Top,Height=32};
            var meta=Grid(new Field[]{new("Equipment evidence (AHU source)"),new("Outside-intake duct ID"),new("Recirculation duct ID"),new("Supply fan ID"),new("Extract fan ID"),new("Network evidence")});meta.AllowUserToAddRows=false;meta.AllowUserToDeleteRows=false;
            Add(meta,plant?.EquipmentSource??saved?.EquipmentSource??"",saved?.OutsideIntakeDuctId??"",saved?.RecirculationDuctId??"",saved?.SupplyFanId??"",saved?.ExtractFanId??"",saved?.Evidence??"");meta.Columns[0].ReadOnly=plant is not null;
            var nodes=Grid(new Field[]{new("Node ID"),new("Kind",Enum.GetNames<J.NodeKind>()),new("Zone ID",editZoneTopology?owner.EnvironmentZoneChoices():plant?.ZoneIds.ToArray()??owner.EnvironmentZoneChoices())});
            var ducts=Grid(new Field[]{new("Duct ID"),new("From node ID"),new("To node ID"),new("Path kind",Enum.GetNames<J.PathKind>()),new("Resistance [Pa/(m³/s)²]"),new("Design opening [0–1]"),new("Source evidence")});
            var fans=Grid(new Field[]{new("Fan ID"),new("From node ID"),new("To node ID"),new("Mode",Enum.GetNames<J.FanMode>()),new("Full-speed pressure [Pa]"),new("Quadratic coefficient [Pa/(m³/s)²]"),new("Internal resistance [Pa/(m³/s)²]"),new("Total efficiency [0–1]"),new("Min speed fraction"),new("Max speed fraction"),new("Max flow [m³/h]"),new("Source evidence")});
            foreach(var n in saved?.Nodes??[])Add(nodes,n.Id,n.Kind.ToString(),n.ZoneId??"");
            foreach(var d in saved?.Ducts??[])Add(ducts,d.Id,d.From,d.To,d.Kind.ToString(),Num(d.ResistancePaPerM3sSquared),Num(d.DesignOpening),d.Evidence);
            foreach(var f in saved?.Fans??[])Add(fans,f.Id,f.From,f.To,f.Mode.ToString(),Num(f.PressureAtFullSpeedPa),Num(f.QuadraticFanCoefficientPaPerM3sSquared),Num(f.InternalResistancePaPerM3sSquared),Num(f.TotalEfficiency),Num(f.MinSpeedFraction),Num(f.MaxSpeedFraction),Num(f.MaxFlowM3H),f.Evidence);
            void Tab(string title,Control c){var p=new TabPage(title);p.Controls.Add(c);inner.TabPages.Add(p);}
            Tab("Network identity",meta);Tab("Nodes",nodes);Tab("Ducts and terminals",ducts);Tab("Fans",fans);
            page.Controls.Add(inner);page.Controls.Add(enabled);tabs.TabPages.Add(page);
            reads.Add(()=>{if(!enabled.Checked)return null;var m=Rows(meta).Single();return new J.FrozenNetwork(id,m[0],Rows(nodes).Select(r=>new J.Node(r[0],Enum.Parse<J.NodeKind>(r[1]),string.IsNullOrEmpty(r[2])?null:r[2])).ToArray(),Rows(ducts).Select(r=>new J.Duct(r[0],r[1],r[2],Enum.Parse<J.PathKind>(r[3]),N(r[4]),N(r[5]),r[6])).ToArray(),Rows(fans).Select(r=>new J.Fan(r[0],r[1],r[2],Enum.Parse<J.FanMode>(r[3]),N(r[4]),N(r[5]),N(r[6]),N(r[7]),N(r[8]),N(r[9]),N(r[10]),r[11])).ToArray(),m[1],m[2],m[3],m[4],m[5]);});
        }
        if(selectedAhu is not null){var selected=tabs.TabPages.Cast<TabPage>().FirstOrDefault(t=>t.Text==selectedAhu);if(selected is not null)tabs.SelectedTab=selected;}
        Show(form,tabs,"One independent graph per AHU. Use explicit node IDs for duct/fan endpoints; the physical air-network validator checks the whole graph and its AHU/zone ownership on Apply.",()=>{
            var value=reads.Select(r=>r()).Where(r=>r is not null).ToArray();var json=JsonSerializer.Serialize(value,new JsonSerializerOptions{Converters={new JsonStringEnumConverter(global::IVANCALC.Eaw.Core.Serialization.LegacyWireNames.EnumIdentityPolicy)}});(save??new Action<string?>(owner.SetNativeNetworkInventory))(json);});
    }
}
#endif
