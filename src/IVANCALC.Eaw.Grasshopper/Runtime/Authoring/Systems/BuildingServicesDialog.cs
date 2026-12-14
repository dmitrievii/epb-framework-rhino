#if !GRASSHOPPER_STUBS
using System.Drawing;
using System.ComponentModel;
using System.Windows.Forms;
using System.Text.Json;
using IVANCALC.Eaw.Grasshopper.Goo;
namespace IVANCALC.Eaw.Grasshopper.Runtime;
internal static class BuildingServicesDialog
{
    static bool Show(string name, string note, IEnumerable<(string,object)> pages,object? resolved,Action save,Action<TabControl>? configure=null,Func<string>? fingerprint=null,Func<bool>? refreshRequired=null,Control? sidebar=null)
    {
        using var form=new Form{Text="Zone Manager — Building / "+name,Width=980,Height=760,MinimumSize=new Size(650,480),StartPosition=FormStartPosition.CenterParent,ShowInTaskbar=false};
        var tabs=new TabControl{Dock=DockStyle.Fill};
        foreach(var (title,model) in pages){var tab=new TabPage(title);if(model is Control control)tab.Controls.Add(control);else {var grid=new PropertyGrid{Dock=DockStyle.Fill,SelectedObject=new EquipmentEditor.Properties(model),HelpVisible=true,ToolbarVisible=false};grid.PropertyValueChanged+=(_,_)=>{grid.SelectedObject=new EquipmentEditor.Properties(model);grid.Refresh();};tab.Controls.Add(grid);}tabs.TabPages.Add(tab);}
        configure?.Invoke(tabs);
        var bar=new FlowLayoutPanel{Dock=DockStyle.Bottom,AutoSize=true,Padding=new Padding(8)};var apply=new Button{Text="Apply",AutoSize=true};var ok=new Button{Text="OK",AutoSize=true};var cancel=new Button{Text="Cancel",AutoSize=true,DialogResult=DialogResult.Cancel};var diagnostics=new Button{Text="Resolved inputs…",AutoSize=true};
        diagnostics.Click+=(_,_)=>{
            using var detail=new Form{Text=name+" — resolved inputs before editing",Width=850,Height=600,StartPosition=FormStartPosition.CenterParent,ShowInTaskbar=false};
            var table=new DataGridView{Dock=DockStyle.Fill,ReadOnly=true,AllowUserToAddRows=false,AllowUserToDeleteRows=false,AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.Fill,RowHeadersVisible=false};table.Columns.Add("p","Resolved property");table.Columns.Add("v","Value");using var doc=JsonDocument.Parse(JsonSerializer.Serialize(resolved));
            void Visit(JsonElement e,string p){if(e.ValueKind==JsonValueKind.Object){foreach(var q in e.EnumerateObject())Visit(q.Value,p+"/"+q.Name);}else if(e.ValueKind==JsonValueKind.Array){int i=0;foreach(var q in e.EnumerateArray())Visit(q,p+"/"+i++);}else table.Rows.Add(p,e.ValueKind==JsonValueKind.String?e.GetString():e.GetRawText());}Visit(doc.RootElement,"");detail.Controls.Add(table);detail.ShowDialog(form);
        };
        bar.Controls.AddRange(new Control[]{diagnostics,apply,ok,cancel});
        if(sidebar is null)form.Controls.Add(tabs);else {var split=new SplitContainer{Dock=DockStyle.Fill,Orientation=Orientation.Vertical,Width=960,SplitterDistance=580,Panel1MinSize=280,Panel2MinSize=210};split.Panel1.Controls.Add(tabs);split.Panel2.Controls.Add(sidebar);form.Controls.Add(split);}
        form.Controls.Add(new Label{Dock=DockStyle.Top,Height=74,Text=note,Padding=new Padding(10)});form.Controls.Add(bar);form.CancelButton=cancel;
        var baseline=fingerprint?.Invoke();bool approved=false;bool restart=false;
        bool Dirty()=>fingerprint is null||fingerprint()!=baseline;
        bool Commit(){try{if(!form.ValidateChildren())return false;if(!Dirty())return true;save();baseline=fingerprint?.Invoke();return true;}catch(Exception ex){MessageBox.Show(form,ex.Message,"Changes not applied",MessageBoxButtons.OK,MessageBoxIcon.Warning);return false;}}
        apply.Click+=(_,_)=>{if(Commit()&&refreshRequired?.Invoke()==true){restart=true;approved=true;form.DialogResult=DialogResult.OK;}};ok.Click+=(_,_)=>{if(Commit()){approved=true;form.DialogResult=DialogResult.OK;}};
        form.FormClosing+=(_,e)=>{if(!approved&&Dirty()&&MessageBox.Show(form,"Discard unapplied changes?","Building equipment",MessageBoxButtons.YesNo,MessageBoxIcon.Warning)!=DialogResult.Yes)e.Cancel=true;};form.ShowDialog();return restart;
    }
    internal static void ShowAhu(NormativeVentilationDraft draft,EawZoneAssignmentPlan plan,Action<NormativeVentilationDraft> save)
    {
        var humid=new HumidifierDraft(draft.Humidifier);var heater=new AirHeaterDraft(draft.AirHeating);
        var sections=new Panel{Dock=DockStyle.Fill};
        var systems=plan.Systems;
        var heatIds=systems?.Heating.SelectMany(h=>h.Data?.ResolvedGenerationPlant?.Generators.Where(g=>g.ServesHeating&&g.Kind==IVANCALC.Eaw.Normative.At2025.H5056_1.H5056GeneratorKind.Boiler).Select(g=>g.Id)??Array.Empty<string>()).Distinct().ToArray()??Array.Empty<string>();
        var coolIds=systems?.Cooling.Where(c=>c.Data?.SharedHydronicCooling is not null).Select(c=>c.Data!.Generator.Machine.Id).Distinct().ToArray()??Array.Empty<string>();
        var head=new FlowLayoutPanel{Dock=DockStyle.Top,Height=88,AutoScroll=true};
        var heat=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,Width=220};var cool=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,Width=220};
        void Choices(ComboBox box,string[] ids,string? current){box.Items.Add("");foreach(var id in ids.Concat(string.IsNullOrEmpty(current)?Array.Empty<string>():new[]{current!}).Distinct())box.Items.Add(id);box.SelectedItem=current??"";}
        Choices(heat,heatIds,draft.HourlySections.HeatingGeneratorId);Choices(cool,coolIds,draft.HourlySections.CoolingGeneratorId);
        head.Controls.Add(new Label{Text="Heating generator (empty = off)",AutoSize=true});head.Controls.Add(heat);head.Controls.Add(new Label{Text="Shared cooling generator",AutoSize=true});head.Controls.Add(cool);
        var grid=new PropertyGrid{Dock=DockStyle.Fill,HelpVisible=true,ToolbarVisible=false};
        void Refresh(){heat.Enabled=draft.HourlySections.Enabled;cool.Enabled=draft.HourlySections.Enabled&&(draft.HourlySections.Cooling!=AhuPhysicalSectionsDraft.CoolingKind.None||!string.IsNullOrEmpty(draft.HourlySections.CoolingGeneratorId));grid.SelectedObject=new ApplicableSections(draft.HourlySections);}
        heat.SelectedIndexChanged+=(_,_)=>{draft.HourlySections.HeatingGeneratorId=string.IsNullOrEmpty(heat.Text)?null:heat.Text;Refresh();};
        cool.SelectedIndexChanged+=(_,_)=>{draft.HourlySections.CoolingGeneratorId=string.IsNullOrEmpty(cool.Text)?null:cool.Text;Refresh();};
        TabControl? ownerTabs=null;TabPage[] legacyTabs=[];
        void UpdateLegacyTabs(){if(ownerTabs is null)return;foreach(var tab in legacyTabs){if(draft.HourlySections.Enabled){if(ownerTabs.TabPages.Contains(tab))ownerTabs.TabPages.Remove(tab);}else if(!ownerTabs.TabPages.Contains(tab))ownerTabs.TabPages.Add(tab);}}
        grid.PropertyValueChanged+=(_,_)=>{Refresh();UpdateLegacyTabs();};Refresh();
        var label=new Label{Dock=DockStyle.Top,Height=58,Text="Uses existing physical AHU, pressure graph and fan inventory. Select existing generators. Targets are the supply temperature fields in AHU. Physical sections remain subject to the existing calculation admission checks."};
        sections.Controls.Add(grid);sections.Controls.Add(head);sections.Controls.Add(label);
        var diagram=new Panel{Dock=DockStyle.Fill,AutoScroll=true,Padding=new Padding(8),BackColor=Color.White};
        void RebuildDiagram(){
            diagram.SuspendLayout();while(diagram.Controls.Count>0)diagram.Controls[0].Dispose();
            var layout=new TableLayoutPanel{Dock=DockStyle.Top,AutoSize=true,ColumnCount=2,Padding=new Padding(4)};layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));
            var supply=new FlowLayoutPanel{Dock=DockStyle.Fill,FlowDirection=FlowDirection.TopDown,AutoSize=true,WrapContents=false};var extract=new FlowLayoutPanel{Dock=DockStyle.Fill,FlowDirection=FlowDirection.TopDown,AutoSize=true,WrapContents=false};
            void Line(FlowLayoutPanel lane,string text)=>lane.Controls.Add(new Label{Text=text,AutoSize=true,MaximumSize=new Size(145,0),Margin=new Padding(3,5,3,5)});
            void Node(FlowLayoutPanel lane,string text,string target){var button=new Button{Text=text,Width=135,Height=46,Margin=new Padding(3),FlatStyle=FlatStyle.Flat};button.Click+=(_,_)=>{var tab=ownerTabs?.TabPages.Cast<TabPage>().FirstOrDefault(x=>x.Text==target);if(tab is not null)ownerTabs!.SelectedTab=tab;};lane.Controls.Add(button);}
            var title=new Label{Text="Airflow schematic",Dock=DockStyle.Top,Height=24,Font=new Font(SystemFonts.DefaultFont,FontStyle.Bold)};
            if(draft.SystemTypeId==NormativeVentilationDraft.SystemTypeIdChoice.NATURAL){Line(supply,"Natural ventilation — no mechanical AHU");layout.Controls.Add(supply,0,0);layout.SetColumnSpan(supply,2);}
            else {
                var path=BuildingWorkspace.AirPath(draft,heater.Topology is not null,humid.Kind is not null);
                Line(supply,"OUTDOOR AIR");Line(supply,"↓");foreach(var part in path){Node(supply,part.Label,part.Target);Line(supply,"↓");}Line(supply,"SUPPLY TO ZONES");
                Line(extract,"EXTRACT FROM ZONES");Line(extract,"↓");Node(extract,"Extract fan","AHU");Line(extract,"↓");if(path.Any(x=>x.Label.StartsWith("Recovery",StringComparison.Ordinal))){Node(extract,"Same heat recovery","AHU");Line(extract,"↓");}Line(extract,"EXHAUST AIR");
                layout.Controls.Add(supply,0,0);layout.Controls.Add(extract,1,0);
            }
            var note=new Label{Text="Functional flow only. Exact installed section order is not specified by this model.",Dock=DockStyle.Top,Height=48};diagram.Controls.Add(layout);diagram.Controls.Add(note);diagram.Controls.Add(title);diagram.ResumeLayout();
        }
        Show("Air handling units","Airflow, recovery and air treatment. Changes are committed with Apply or OK.",new (string,object)[]{("AHU",draft),("Physical sections",sections),("Normative humidifier",humid),("Normative air heater",heater)},new{Ventilation=plan.Systems?.Ventilation,Rlt=plan.Systems?.Rlt},()=>{draft.Humidifier=humid.Build();draft.AirHeating=heater.Build();save(draft);},tabs=>{ownerTabs=tabs;legacyTabs=tabs.TabPages.Cast<TabPage>().Where(t=>t.Text.StartsWith("Normative ",StringComparison.Ordinal)).ToArray();UpdateLegacyTabs();tabs.SelectedIndexChanged+=(_,_)=>RebuildDiagram();foreach(var tab in tabs.TabPages.Cast<TabPage>())foreach(var pg in tab.Controls.OfType<PropertyGrid>())pg.PropertyValueChanged+=(_,_)=>RebuildDiagram();grid.PropertyValueChanged+=(_,_)=>RebuildDiagram();heat.SelectedIndexChanged+=(_,_)=>RebuildDiagram();cool.SelectedIndexChanged+=(_,_)=>RebuildDiagram();RebuildDiagram();},()=>JsonSerializer.Serialize(new{draft,humid,heater}),sidebar:diagram);
    }
    private sealed class ApplicableSections(AhuPhysicalSectionsDraft draft):CustomTypeDescriptor
    {
        public override PropertyDescriptorCollection GetProperties()=>GetProperties(null);
        public override PropertyDescriptorCollection GetProperties(Attribute[]? attributes)
        {
            var props=TypeDescriptor.GetProperties(draft,attributes).Cast<PropertyDescriptor>().Where(p=>
                p.Name==nameof(draft.Enabled)||draft.Enabled&&p.Name!=nameof(draft.HeatingGeneratorId)&&p.Name!=nameof(draft.CoolingGeneratorId)&&
                (p.Category switch{"Heating"=>!string.IsNullOrWhiteSpace(draft.HeatingGeneratorId)||p.GetValue(draft) is not null,
                "Cooling"=>p.Name==nameof(draft.Cooling)||draft.Cooling!=AhuPhysicalSectionsDraft.CoolingKind.None||p.GetValue(draft) is not null,
                "Wet contact" or "Water side"=>draft.Cooling==AhuPhysicalSectionsDraft.CoolingKind.Wet||p.GetValue(draft) is not null,
                "Humidification"=>p.Name==nameof(draft.Humidification)||(p.Name==nameof(draft.HumidifierElectricKw)?draft.Humidification==AhuPhysicalSectionsDraft.HumidifierKind.ElectricSteam:draft.Humidification!=AhuPhysicalSectionsDraft.HumidifierKind.None)||p.GetValue(draft) is not null,
                "Atomization pump"=>draft.Humidification==AhuPhysicalSectionsDraft.HumidifierKind.HighPressureEvaporative||p.GetValue(draft) is not null,
                "H5057 humidification"=>p.Name==nameof(draft.MonthlyHumidityRequirement)||draft.Humidification==AhuPhysicalSectionsDraft.HumidifierKind.IdealEvaporative||draft.Humidification==AhuPhysicalSectionsDraft.HumidifierKind.HighPressureEvaporative&&p.Name!=nameof(draft.MonthlyEvaporativeType)||p.GetValue(draft) is not null,
                "H5057 air heating"=>p.Name==nameof(draft.MonthlyHeatingTopology)||draft.MonthlyHeatingTopology is not null||p.GetValue(draft) is not null,
                "Heating hydraulics"=>draft.ReheatAfterDehumidification||draft.HeatingHydraulics.Enabled,
                "Cooling hydraulics"=>draft.Cooling==AhuPhysicalSectionsDraft.CoolingKind.Wet||draft.CoolingHydraulics.Enabled,
                "Heating water side"=>draft.ReheatAfterDehumidification||p.GetValue(draft) is not null,
                "Control"=>draft.HeatingChangeover||draft.ReheatAfterDehumidification||draft.Cooling==AhuPhysicalSectionsDraft.CoolingKind.Wet&&!string.IsNullOrWhiteSpace(draft.HeatingGeneratorId),_=>true})).ToArray();
            return new PropertyDescriptorCollection(props,true);
        }
        public override object GetPropertyOwner(PropertyDescriptor? pd)=>draft;
    }
    internal static bool ShowCooling(CoolingDraft draft,EawZoneAssignmentPlan plan,Action<CoolingDraft> save)
    {
        var originalTechnology=draft.SystemType;var pages=new List<(string,object)>{("Cooling machine",draft)};var cores=(plan.NormativeCoolingPartitions??plan.Systems?.Cooling??Array.Empty<EawCoolingSystem>()).Select(x=>x.Data?.CoreDefinition).ToArray();var core=cores.Length==1?cores[0]:null;var existing=draft.Existing;
        var s=string.IsNullOrWhiteSpace(draft.SharedHydronicJson)&&!draft.Hydronic.Enabled&&core?.StaticPumpCircuit is {} sp?new PumpDraft(sp,existing?.StaticPump):null;
        var r=core?.RltPumpCircuit is {} rp?new PumpDraft(rp,existing?.RltOnlyBranch?.Pump??existing?.RltPump):null;
        if(s!=null)pages.Add(("Static pump",s));if(r!=null)pages.Add(("AHU pump",r));
        var branchDraft=new RltBranchDraft(existing?.RltOnlyBranch);pages.Add(("AHU-only branch",branchDraft));
        pages.Add(("Hourly dry water circuit",draft.Hydronic));
        var sharedText=new TextBox{Dock=DockStyle.Fill,Multiline=true,ScrollBars=ScrollBars.Both,AcceptsReturn=true,AcceptsTab=true,WordWrap=false,Text=draft.SharedHydronicJson??""};
        {
            var page=new Panel{Dock=DockStyle.Fill};page.Controls.Add(sharedText);page.Controls.Add(new Label{Dock=DockStyle.Top,Height=54,Text="Advanced declaration: shared chiller or fan-coil connections. Existing source schema and admission restrictions apply. Clear to restore source partitions."});pages.Add(("Advanced shared declaration",page));
        }
        return Show("Cooling plant","Apply a technology change to reload its resolved equipment and pump fields automatically. Exchanger ownership is locked. For AHU-only cooling, declare the matching branch explicitly. Other multi-machine topology remains restricted.",pages,cores,()=>{draft.SharedHydronicJson=string.IsNullOrWhiteSpace(sharedText.Text)?null:sharedText.Text;if(draft.SharedHydronicJson is not null){save(draft);return;}var e=existing??new EawCoolingPhysicalEquipment();var staticPump=s?.Build();var rltPump=r?.Build();var branch=branchDraft.Build();if(branch!=null&&staticPump!=null)throw new ArgumentException("Clear the static pump before selecting AHU-only cooling.");if(branch!=null&&rltPump!=null&&(rltPump.GeneratorHeatExchanger!=branch.Pump.GeneratorHeatExchanger||rltPump.ConsumerHeatExchanger!=branch.Pump.ConsumerHeatExchanger))throw new ArgumentException("The AHU pump and branch exchangers must agree.");draft.Existing=branch is not null?e with{StaticPump=null,RltPump=null,RltOnlyBranch=branch with{Pump=rltPump??branch.Pump}}:e with{StaticPump=staticPump,RltPump=rltPump,RltOnlyBranch=null};if(draft.Existing==new EawCoolingPhysicalEquipment())draft.Existing=null;save(draft);},tabs=>{
            var extra=tabs.TabPages.Cast<TabPage>().Where(t=>t.Text is "AHU-only branch" or "Hourly dry water circuit" or "Advanced shared declaration").ToArray();
            void UpdateTabs(){bool central=draft.SystemType==CoolingDraft.Technology.WATER_COOLED_CENTRAL_COMPRESSION;foreach(var tab in extra){bool visible=tab.Text switch{"AHU-only branch"=>central||branchDraft.Installed,"Hourly dry water circuit"=>central||draft.Hydronic.Enabled,_=>central||draft.SystemType==CoolingDraft.Technology.RLT_PLUS_FANCOIL_COMPRESSION||!string.IsNullOrWhiteSpace(sharedText.Text)};if(visible&&!tabs.TabPages.Contains(tab))tabs.TabPages.Add(tab);else if(!visible&&tabs.TabPages.Contains(tab))tabs.TabPages.Remove(tab);}}
            tabs.TabPages[0].Controls.OfType<PropertyGrid>().First().PropertyValueChanged+=(_,_)=>UpdateTabs();UpdateTabs();
        },()=>JsonSerializer.Serialize(new{draft,s,r,branchDraft,Shared=sharedText.Text}),()=>draft.SystemType!=originalTechnology);
    }
}
#endif
