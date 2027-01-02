#if !GRASSHOPPER_STUBS
using System.Drawing;
using System.Globalization;
using System.Text.Json;
using System.Windows.Forms;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using B=IVANCALC.Eaw.Normative.At2025.H5056_1.H5056SharedMonthlyBuildingBalance;
using J=IVANCALC.Eaw.Normative.At2025.H5056_1.H5056SharedMonthlyMaterialization;
using A=IVANCALC.Eaw.Grasshopper.Runtime.BuildingEquipmentAuthoring;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>Modal projection of the single existing installed monthly owner. Never commits until accepted.</summary>
internal static class BuildingEquipmentDialog
{
    static Button Button(string text)=>new(){Text=text,AutoSize=true,Margin=new Padding(5)};
    static Form Window(string title)=>new(){Text=title,StartPosition=FormStartPosition.CenterParent,Width=1050,Height=760,MinimumSize=new Size(780,480),ShowInTaskbar=false};
    static FlowLayoutPanel Bar(DockStyle dock=DockStyle.Bottom)=>new(){Dock=dock,AutoSize=true,WrapContents=true,Padding=new Padding(8)};
    static DataGridView Grid()=>new(){Dock=DockStyle.Fill,AllowUserToAddRows=false,AllowUserToDeleteRows=false,AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.Fill,RowHeadersVisible=false,EditMode=DataGridViewEditMode.EditOnEnter,SelectionMode=DataGridViewSelectionMode.CellSelect};
    static void Error(Exception ex)=>MessageBox.Show(ex.Message,"Building equipment",MessageBoxButtons.OK,MessageBoxIcon.Warning);
    internal static void Show(EawZoneAssignmentPlan plan,string seed,string section,bool canSave,bool canCreate,Action<string?> save,
        Action? resolvedProperties=null,Action? sourceProperties=null,IReadOnlyList<string>? capacity=null,Func<EawZoneAssignmentPlan>? reloadPlan=null,Func<string>? reloadSeed=null,Func<bool>? reloadCanSave=null,Func<bool>? reloadCanCreate=null,Action? districtBoundary=null,Action? coolingEditor=null)
    {
        using var form=Window("Zone Manager — Building / "+section);
        var status=new Label{Dock=DockStyle.Top,Height=58,Padding=new Padding(10),Text="Building-level equipment. Edit applicable physical properties in the current equipment declaration or System Set. Read-only data retain their source."};
        var tabs=new TabControl{Dock=DockStyle.Fill};var bar=Bar();
        var create=Button("Add supported plant…");var splitPlant=Button("Add independent plant…");var apply=Button("Apply");var ok=Button("OK");var clear=Button("Remove saved plant");var close=Button("Close");var advanced=Button("Model diagnostics…");
        var resolved=Button("Effective properties…");var source=Button("Physical properties…");
        bar.Controls.AddRange(new Control[]{create,splitPlant,resolved,source,apply,ok,clear,advanced,close});form.Controls.Add(tabs);form.Controls.Add(status);form.Controls.Add(bar);form.CancelButton=close;close.Click+=(_,_)=>form.Close();
        string working=seed;bool reviewing=false;bool approvedClose=false;var rows=new List<(A.Field field,DataGridViewRow row,int cell)>();
        bool FinishEdits(){foreach(TabPage tab in tabs.TabPages)foreach(var g in tab.Controls.OfType<DataGridView>())if(!g.EndEdit())return false;return true;}
        bool Dirty()=>working!=seed||rows.Any(x=>x.field.Editable&&(Convert.ToString(x.row.Cells[x.cell].Value,CultureInfo.InvariantCulture)??"")!=x.field.Value);
        bool Leave(){if(!FinishEdits())return false;return !Dirty()||MessageBox.Show(form,"Discard unapplied changes?","Building equipment",MessageBoxButtons.YesNo,MessageBoxIcon.Warning)==DialogResult.Yes;}
        void Reload(){if(reloadSeed is not null)seed=reloadSeed();canSave=reloadCanSave?.Invoke()??canSave;canCreate=reloadCanCreate?.Invoke()??canCreate;capacity=null;working=seed;reviewing=false;if(reloadPlan is not null){try{plan=reloadPlan();}catch(InvalidOperationException){status.Text="Changes saved; resolve the model before further editing.";approvedClose=true;form.Close();return;}}Populate();}
        void Move(Action? action){if(action is null||!Leave())return;working=seed;reviewing=false;Populate();try{action();}catch(Exception ex){Error(ex);}finally{Reload();}}
        if(districtBoundary is not null&&section=="Distribution"){var district=Button("Common pipe destinations…");bar.Controls.Add(district);district.Click+=(_,_)=>Move(districtBoundary);}
        if(coolingEditor is not null&&section=="Generation"){var cooling=Button("Cooling generator…");bar.Controls.Add(cooling);cooling.Click+=(_,_)=>Move(coolingEditor);}
        void Overview(PhysicalGraphExecution.Graph? graph)
        {
            var tab=new TabPage("Equipment");var grid=Grid();grid.ReadOnly=true;grid.SelectionMode=DataGridViewSelectionMode.FullRowSelect;grid.MultiSelect=false;
            var devices=graph is null?Array.Empty<EquipmentEditor.DeviceRow>():EquipmentEditor.Devices(graph,section).ToArray();
            if(devices.Length>0){
                grid.Columns.Add("item","Device");grid.Columns.Add("technology","Technology");grid.Columns.Add("services","Services");grid.Columns.Add("zones","Zones");
                grid.Columns[3].FillWeight=40;
                foreach(var device in devices){var i=grid.Rows.Add(device.Name,device.Technology,device.Services,device.ZoneCount);grid.Rows[i].Tag=device.Id;}
                grid.CellDoubleClick+=(_,e)=>{if(e.RowIndex<0||grid.Rows[e.RowIndex].Tag is not string id)return;if(section=="Storage"&&BuildingWorkspace.Cylinders(working).Any(c=>c.Id==id)){EditCylinder(id,false);return;}var page=tabs.TabPages.Cast<TabPage>().FirstOrDefault(t=>t.Tag is string deviceId&&deviceId==id);if(page is not null){tabs.SelectedTab=page;return;}
                    if(districtBoundary is not null&&id==DistrictBoundaryAuthoring.Owner(plan)){Move(districtBoundary);return;}
                    if(coolingEditor is not null&&devices.Count(x=>x.Services=="Cooling")==1&&devices.Any(x=>x.Id==id&&x.Services=="Cooling")&&string.IsNullOrWhiteSpace(working)){Move(coolingEditor);return;}
                    if(devices.Length==1&&string.IsNullOrWhiteSpace(working)&&sourceProperties is not null){Move(sourceProperties);return;}
                    MessageBox.Show(form,"No independently editable device properties are admitted for this source. Use the common preset or effective properties editor when available.","Device properties");};
            }else{
                grid.Columns.Add("item","Equipment / service");grid.Columns.Add("value","Current configuration");
                var description=EquipmentUiPresentation.BuildingRows(plan,section,working);
                foreach(var row in description)grid.Rows.Add(row.Item,row.Configuration);
                if(description.Count==0&&section!="Renewables")grid.Rows.Add("Equipment","No resolved equipment for this service");
                if(section=="Renewables" && plan.Systems is {} systems)
                {
                    foreach(var pv in systems.Photovoltaic.Where(x=>!x.IsPlaceholder&&x.Data is not null).Select(x=>x.Data!))grid.Rows.Add("External PV",$"{pv.PvSurfaces.Count} surface(s) · {pv.TotalAreaSquareMetres:0.##} m² · {pv.TotalPeakPowerKilowatts:0.##} kWp");
                    foreach(var solar in systems.SolarThermal.Where(x=>!x.IsPlaceholder&&x.Data is not null).Select(x=>x.Data!))grid.Rows.Add("External solar thermal",$"{solar.CollectorAreaSquareMetres:0.##} m² · {solar.ServedService}");
                    
                }
            }
            grid.ClearSelection();tab.Controls.Add(grid);tabs.TabPages.Add(tab);
        }
        void InsulationCell(DataGridViewRow row,int cell,A.Field field)
        {
            var choices=A.SharedPipeInsulationChoices().Select(x=>x.ToString()).Append(field.Value).Distinct(StringComparer.Ordinal).Select(x=>new{Id=x,Label=PhysicalSystemUiCatalog.PipeInsulationLabel(x)}).ToArray();
            var editor=new DataGridViewComboBoxCell{DataSource=choices,DisplayMember="Label",ValueMember="Id",Value=field.Value,ReadOnly=!canSave||!field.Editable};
            row.Cells[cell]=editor;rows.Add((field,row,cell));
        }
        HashSet<string> PipeTable()
        {
            var shown=new HashSet<string>(StringComparer.Ordinal);
            if(section!="Distribution"||reviewing)return shown;
            var pipes=BuildingWorkspace.DeclaredPipes(working);if(pipes.Count==0)return shown;
            var tab=new TabPage("Pipe network");var grid=Grid();
            grid.Columns.Add("circuit","Circuit");grid.Columns.Add("section","Section");grid.Columns.Add("length","Length [m]");grid.Columns.Add("insulation","Insulation ratio");grid.Columns.Add("location","Location");
            foreach(var pipe in pipes){
                var row=grid.Rows[grid.Rows.Add(pipe.Circuit,pipe.Section,pipe.Length.Value,PhysicalSystemUiCatalog.PipeInsulationLabel(pipe.Insulation.Value),pipe.Location)];
                for(int c=0;c<5;c++)row.Cells[c].ReadOnly=true;
                if(shown.Add(pipe.Length.Path)){row.Cells[2].ReadOnly=!canSave||!pipe.Length.Editable;rows.Add((pipe.Length,row,2));}
                if(shown.Add(pipe.Insulation.Path))InsulationCell(row,3,pipe.Insulation);
                else row.Cells[3].Value="Same as DHW supply";
            }
            var total=new Label{Dock=DockStyle.Bottom,Height=54,Padding=new Padding(8)};
            void Totals(){var values=new Dictionary<string,double>();bool valid=true;foreach(DataGridViewRow row in grid.Rows){try{var v=Number(row.Cells[2].Value,"length");if(v<0)throw new ArgumentException();var key=(string)row.Cells[0].Value!;values[key]=values.GetValueOrDefault(key)+v;}catch(ArgumentException){valid=false;}}total.Text=valid?string.Join(" · ",values.Select(x=>$"{x.Key}: {x.Value:0.##} m"))+"\nCommon sections counted once. Local branches are not admitted by this shared contract.":"Complete valid nonnegative lengths before applying.";}
            grid.CellValueChanged+=(_,_)=>Totals();Totals();tab.Controls.Add(grid);tab.Controls.Add(total);tabs.TabPages.Add(tab);return shown;
        }
        void EditCylinder(string id,bool replace){try{
            if(!canSave||!FinishEdits())return;
            var candidate=CylinderDraft(plan,PropertyDraft(),id,replace);if(candidate is null)return;working=candidate;Populate();
        }catch(Exception ex){Error(ex);}}
        bool CylinderTable(){
            if(section!="Storage"||reviewing)return false;
            var cylinders=BuildingWorkspace.Cylinders(working);if(cylinders.Count==0)return false;
            var tab=new TabPage("DHW cylinders");var grid=Grid();grid.ReadOnly=true;grid.SelectionMode=DataGridViewSelectionMode.FullRowSelect;grid.MultiSelect=false;
            grid.Columns.Add("name","Storage");grid.Columns.Add("volume","Volume [L]");grid.Columns.Add("generator","Charging source");grid.Columns.Add("circuit","Circuit");grid.Columns.Add("location","Location");
            foreach(var c in cylinders){var i=grid.Rows.Add(c.Name,c.Litres,c.Generator,c.Circuit,c.Location);grid.Rows[i].Tag=c.Id;}
            var buttons=Bar();var edit=Button("Edit cylinder…");var replace=Button("Replace cylinder…");
            void Enable(){edit.Enabled=replace.Enabled=canSave&&grid.CurrentRow?.Tag is string;}
            grid.SelectionChanged+=(_,_)=>Enable();grid.CellDoubleClick+=(_,e)=>{if(e.RowIndex>=0&&grid.Rows[e.RowIndex].Tag is string id)EditCylinder(id,false);};
            edit.Click+=(_,_)=>{if(grid.CurrentRow?.Tag is string id)EditCylinder(id,false);};replace.Click+=(_,_)=>{if(grid.CurrentRow?.Tag is string id)EditCylinder(id,true);};
            buttons.Controls.AddRange(new Control[]{edit,replace,new Label{AutoSize=true,Text=$"Total DHW storage: {cylinders.Sum(c=>c.Litres):0.##} L"}});tab.Controls.Add(grid);tab.Controls.Add(buttons);tabs.TabPages.Add(tab);Enable();return true;
        }
        void Populate()
        {
            while(tabs.TabPages.Count>0){var old=tabs.TabPages[0];tabs.TabPages.RemoveAt(0);old.Dispose();}rows.Clear();
            PhysicalGraphExecution.Graph? graph=null;
            if(!string.IsNullOrWhiteSpace(working))try{graph=PhysicalGraphExecution.DescribeSaved(plan,working);}catch(InvalidOperationException){}catch(ArgumentException){}
            if(string.IsNullOrWhiteSpace(working)&&plan.BuildingOwnershipView is not null&&(section is "Generation" or "Distribution" or "Storage"))
                try{graph=PhysicalGraphExecution.DescribeOrdinary(plan);}catch(InvalidOperationException){}
            Overview(graph);
            var pipeFields=PipeTable();var cylindersShown=CylinderTable();
            if((section is "Generation" or "Distribution")&&!string.IsNullOrWhiteSpace(working)){
                var operations=BuildingWorkspace.Operations(working);
                if(operations.Count>0){var tab=new TabPage("Operating strategy");var grid=Grid();grid.ReadOnly=true;grid.Columns.Add("circuit","Circuit");grid.Columns.Add("generator","Connected generators");grid.Columns.Add("strategy","Operating strategy");grid.Columns.Add("rating","Rated power");foreach(var op in operations)grid.Rows.Add(op.Circuit,op.Generators,op.Strategy,op.Rating);tab.Controls.Add(grid);tab.Controls.Add(new Label{Dock=DockStyle.Bottom,Height=46,Text="Strategy is defined by the admitted physical topology. Shared ratings are not additive; alternative generator ratings are not simultaneous capacity. Change ratings in the corresponding equipment editor."});tabs.TabPages.Add(tab);}
            }
            if(section=="Storage"&&plan.Systems is {} systems&&systems.Battery.Any(x=>!x.IsPlaceholder&&x.Data is not null)){
                var tab=new TabPage("Electrical storage");var grid=Grid();grid.ReadOnly=true;grid.Columns.Add("item","Storage");grid.Columns.Add("value","Usable capacity / source");
                foreach(var battery in systems.Battery.Where(x=>!x.IsPlaceholder&&x.Data is not null).Select(x=>x.Data!))grid.Rows.Add("Battery",$"{battery.UsableCapacityKilowattHours:0.##} kWh · edit in connected component");tab.Controls.Add(grid);tabs.TabPages.Add(tab);
            }

            // Preserve explicit source quantities without inferring a physical network total from zone rows.
            if(string.IsNullOrWhiteSpace(working)&&graph is not null&&EquipmentEditor.Devices(graph,section).Count>0){
                var inputs=EquipmentUiPresentation.BuildingRows(plan,section,working);
                if(inputs.Count>0){var tab=new TabPage("Service inputs");var grid=Grid();grid.ReadOnly=true;grid.Columns.Add("service","Service source");grid.Columns.Add("quantities","Declared / automatic inputs (not physical totals)");grid.Columns[1].FillWeight=250;foreach(var row in inputs)grid.Rows.Add(row.Item,row.Configuration);tab.Controls.Add(grid);tabs.TabPages.Add(tab);}
            }
            var names=new Dictionary<string,string>(StringComparer.Ordinal);
            if(graph is not null){foreach(var kind in graph.Nodes.GroupBy(n=>n.Kind)){int i=0;foreach(var n in kind)names[n.Id]=n.Kind+" "+(++i)+" · "+n.Technology;}}
            string Group(A.Field f){var id=graph is null?null:reviewing?EquipmentEditor.DeviceFor(f,graph):EquipmentEditor.SectionDeviceFor(f,graph,section);return id??"";}
            if(!string.IsNullOrWhiteSpace(working))foreach(var group in A.Fields(working).Where(f=>(reviewing||f.Section==section)&&!pipeFields.Contains(f.Path)&&!(cylindersShown&&f.Editable&&f.Path.EndsWith("/dhwNetwork/storageVolumeLitres",StringComparison.Ordinal))).GroupBy(Group))
            {
                var tab=new TabPage(group.Key.Length>0&&names.TryGetValue(group.Key,out var deviceName)?deviceName:"Common properties"){Tag=group.Key};var grid=Grid();grid.Columns.Add("name","Property");grid.Columns.Add("unit","Unit");grid.Columns.Add("value","Declared value");grid.Columns.Add("status","Applicability / source");
                grid.Columns[1].FillWeight=25;grid.Columns[2].FillWeight=70;for(int i=0;i<4;i++)grid.Columns[i].ReadOnly=i!=2;
                foreach(var field in group)
                {
                    if(!reviewing&&!field.Editable&&(field.Value is "null" or ""||field.Path.Contains("/provenance/",StringComparison.OrdinalIgnoreCase)||field.Path.EndsWith("/id",StringComparison.OrdinalIgnoreCase)))continue;
                    var row=grid.Rows[grid.Rows.Add(field.Name,field.Unit,field.Value,field.Editable&&canSave?field.Status:"Read only · "+field.Status)];row.Cells[2].ReadOnly=!canSave||!field.Editable;if(A.IsSharedPipeInsulationProperty(field.Path))InsulationCell(row,2,field);else rows.Add((field,row,2));
                }
                if(grid.Rows.Count>0){tab.Controls.Add(grid);tabs.TabPages.Add(tab);}else{grid.Dispose();tab.Dispose();}
            }
            bool ordinary=graph?.ExecutionRoute is PhysicalGraphExecution.Route.None or PhysicalGraphExecution.Route.OrdinaryShared;
            var visibleLinks=graph is null?Array.Empty<PhysicalGraphExecution.ServiceLink>():EquipmentEditor.SectionConnections(graph,section);
            if(visibleLinks.Count>0)
            {
                var tab=new TabPage("Service connections");var grid=Grid();grid.ReadOnly=true;grid.SelectionMode=DataGridViewSelectionMode.FullRowSelect;grid.MultiSelect=false;
                grid.Columns.Add("zone","Zone");grid.Columns.Add("service","Service");grid.Columns.Add("role","Connection");grid.Columns.Add("device","Equipment");
                foreach(var link in visibleLinks){var index=grid.Rows.Add(plan.Rows.FirstOrDefault(z=>z.ZoneId==link.ZoneId)?.ZoneName??link.ZoneId,link.Service,link.Role,names.TryGetValue(link.NodeId,out var name)?name:link.NodeId);grid.Rows[index].Tag=link.ZoneId;}
                var actions=Bar();var exchange=Button("Exchange heating + DHW connections…");var note=new Label{AutoSize=true,Text="Select a zone. Only compatible independent circuits can be exchanged; changes remain pending until Apply."};
                void Enable(){exchange.Enabled=!ordinary&&canSave&&grid.CurrentRow?.Tag is string zone&&EquipmentEditor.ConnectionChoices(plan,working,zone).Count>0;}
                if(!ordinary&&section=="Distribution")grid.SelectionChanged+=(_,_)=>Enable();exchange.Click+=(_,_)=>{try{
                    if(!FinishEdits()||grid.CurrentRow?.Tag is not string first)return;
                    var candidate=PropertyDraft();var choices=EquipmentEditor.ConnectionChoices(plan,candidate,first);if(choices.Count==0)throw new InvalidOperationException("No compatible independent circuit exchange is available.");
                    using var chooser=Window("Exchange complete heating + DHW connections");chooser.Width=620;chooser.Height=230;chooser.MinimumSize=new Size(500,180);
                    var combo=new ComboBox{Dock=DockStyle.Top,DropDownStyle=ComboBoxStyle.DropDownList};foreach(var id in choices)combo.Items.Add((plan.Rows.FirstOrDefault(z=>z.ZoneId==id)?.ZoneName??id)+" · "+id);combo.SelectedIndex=0;
                    var buttons=Bar();var accept=Button("Stage exchange");var cancel=Button("Cancel");accept.DialogResult=DialogResult.OK;cancel.DialogResult=DialogResult.Cancel;buttons.Controls.AddRange(new Control[]{accept,cancel});chooser.Controls.Add(combo);chooser.Controls.Add(buttons);chooser.AcceptButton=accept;chooser.CancelButton=cancel;
                    if(chooser.ShowDialog(form)!=DialogResult.OK)return;
                    var next=EquipmentEditor.ExchangeConnections(plan,candidate,first,choices[combo.SelectedIndex]);working=next;Populate();tabs.SelectedTab=tabs.TabPages.Cast<TabPage>().FirstOrDefault(t=>t.Text=="Service connections");
                }catch(Exception ex){Error(ex);}};
                if(!ordinary&&section=="Distribution"){actions.Controls.AddRange(new Control[]{exchange,note});if(canSave&&IndependentPlantAuthoring.IsContract(working)&&IndependentPlantAuthoring.CanUseBoilerTopologyEditor(working)){
                    var reassign=Button("Reassign plants…");actions.Controls.Add(reassign);reassign.Click+=(_,_)=>{try{if(!FinishEdits())return;var next=ReassignPlants(plan,PropertyDraft());if(next is null)return;working=next;Populate();}catch(Exception ex){Error(ex);}};
                    }tab.Controls.Add(actions);}else{actions.Dispose();exchange.Dispose();note.Dispose();}tab.Controls.Add(grid);tabs.TabPages.Add(tab);if(!ordinary&&section=="Distribution")Enable();
            }
            
            bool localRenewable=section=="Renewables"&&plan.Rows.Count==1&&plan.Rows[0].UseProfileId=="WG_1_2"&&plan.BuildingOwnershipView is {BuildingEquipment.Count:0};
            splitPlant.Visible=canSave&&!reviewing&&(section is "Generation" or "Distribution")&&IndependentPlantAuthoring.CanUseBoilerTopologyEditor(working)&&IndependentPlantAuthoring.DeclaredGroups(working).Any(IndependentPlantAuthoring.CanSplit);
            create.Visible=canCreate&&string.IsNullOrWhiteSpace(working)&&(section=="Generation"||localRenewable);
            create.Text=localRenewable?"Add heat pump / solar plant…":plan.BuildingOwnershipView is {BuildingEquipment.Count:>0} ? "Replace ordinary heating/DHW…" : "Add supported plant…";
            apply.Visible=canSave&&!string.IsNullOrWhiteSpace(working)&&(reviewing||working!=seed||rows.Any(x=>x.field.Editable));ok.Visible=apply.Visible;clear.Visible=canSave&&!string.IsNullOrWhiteSpace(seed)&&section=="Generation";
            resolved.Visible=resolvedProperties is not null&&section!="Renewables"&&string.IsNullOrWhiteSpace(working);source.Visible=sourceProperties is not null&&string.IsNullOrWhiteSpace(working);
            status.Text=reviewing?"Review equipment declarations before applying.":string.IsNullOrWhiteSpace(working)?"Select equipment to inspect or edit its available properties.":"Double-click an equipment row to open its properties; Apply commits the complete draft.";
            if(section=="Generation"&&capacity is {Count:>0})status.Text+=" "+string.Join(" · ",capacity);
        }
        splitPlant.Click+=(_,_)=>{try{
            if(!FinishEdits())return;
            var candidate=SplitPlant(plan,PropertyDraft());if(candidate is null)return;
            working=candidate;reviewing=true;Populate();
        }catch(Exception ex){Error(ex);}};
        create.Click+=(_,_)=>{try{
            if(section=="Renewables"){var local=NewLocalPlant(plan);if(local is not null){working=local;reviewing=true;Populate();}return;}
            var choices=new List<(string Name,Func<string?> Create)>{("Conventional heating / DHW plant",()=>NewPlant(plan))};
            if(plan.Rows.Count>=2)choices.Add(("Independent plant groups",()=>NewIndependent(plan)));
            if(plan.Rows.Count>0&&plan.Rows.All(z=>z.UseProfileId=="WG_1_2"))
                choices.Add(("Shared heat pump + indirect DHW cylinder",()=>NewShared(plan,true,true)));
            if(plan.Rows.Count==1&&plan.Rows[0].UseProfileId=="WG_1_2")
                choices.Add(("Gas or pellet boiler + indirect DHW cylinder",()=>NewShared(plan)));
            if(plan.Rows.Count==1&&plan.Rows[0].UseProfileId=="WG_1_2"){
                choices.Add(("Air/water heat pump + log boiler — bivalent alternative",()=>NewLocalPlant(plan,LocalPlantDraft.Topology.AirHeatPumpWithLogBoiler)));}
            if(plan.Rows.Count==1&&plan.Rows[0].UseProfileId=="WG_1_2"&&plan.BuildingOwnershipView is {BuildingEquipment.Count:0}){
                choices.Add(("Local heat pump / renewables",()=>NewLocalPlant(plan)));
                choices.Add(("Fuel cell / backup",()=>{var d=new FuelCellDraft();return NewRemainingPlant("Fuel cell / backup",d,()=>d.Build(plan));}));}
            if(plan.Rows.Count==1&&plan.Rows[0].UseProfileId=="WG_10_PLUS"&&plan.BuildingOwnershipView is {BuildingEquipment.Count:0})choices.Add(("Central gas absorption / local DHW cylinders",()=>{var d=new GasAbsorptionDraft();return NewRemainingPlant("Central gas absorption / local DHW cylinders",d,()=>d.Build(plan));}));
            using var chooser=Window("Create physical plant");chooser.Width=620;chooser.Height=230;chooser.MinimumSize=new Size(500,180);
            var kind=new ComboBox{Dock=DockStyle.Top,DropDownStyle=ComboBoxStyle.DropDownList};foreach(var item in choices)kind.Items.Add(item.Name);kind.SelectedIndex=0;
            var buttons=Bar();var chooserOk=Button("Continue…");var cancel=Button("Cancel");chooserOk.DialogResult=DialogResult.OK;cancel.DialogResult=DialogResult.Cancel;buttons.Controls.AddRange(new Control[]{chooserOk,cancel});chooser.Controls.Add(kind);chooser.Controls.Add(buttons);chooser.Controls.Add(new Label{Dock=DockStyle.Top,Height=42,Padding=new Padding(8),Text="Choose the applicable physical plant technology."});chooser.AcceptButton=chooserOk;chooser.CancelButton=cancel;
            if(chooser.ShowDialog()!=DialogResult.OK)return;var candidate=choices[kind.SelectedIndex].Create();if(candidate is not null){working=candidate;reviewing=true;Populate();}
        }catch(Exception ex){Error(ex);}};
        string PropertyDraft(){var edits=rows.Where(x=>x.field.Editable).ToDictionary(x=>x.field.Path,x=>{var value=Convert.ToString(x.row.Cells[x.cell].Value,CultureInfo.InvariantCulture)??"";return value==x.field.Value||A.IsSharedPipeInsulationProperty(x.field.Path)||A.IsDeclaredProperty(x.field.Path)&&string.IsNullOrWhiteSpace(value)?value:Number(value,x.field.Name).ToString("R",CultureInfo.InvariantCulture);});return A.Apply(working,edits);}
        bool Apply(){try{if(!FinishEdits())throw new InvalidOperationException("Finish the current cell edit first.");if(!Dirty())return true;var candidate=PropertyDraft();if(string.IsNullOrWhiteSpace(seed)&&plan.BuildingOwnershipView is {BuildingEquipment.Count:>0} && MessageBox.Show("Replace the ordinary heating and DHW preset with this explicitly declared physical plant? Existing preset heating/DHW will be disabled. Other services are not changed.","Confirm physical plant replacement",MessageBoxButtons.YesNo,MessageBoxIcon.Question)!=DialogResult.Yes)return false;save(candidate);Reload();return true;}catch(Exception ex){Error(ex);return false;}}
        apply.Click+=(_,_)=>Apply();ok.Click+=(_,_)=>{if(Apply()){approvedClose=true;form.Close();}};
        clear.Click+=(_,_)=>{if(MessageBox.Show("Remove the entire saved physical plant?","Building equipment",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;try{save(null);Reload();}catch(Exception ex){Error(ex);}};
        resolved.Click+=(_,_)=>Move(resolvedProperties);source.Click+=(_,_)=>Move(sourceProperties);
        advanced.Click+=(_,_)=>ShowDiagnostics(plan,working);
        // Cancel/close discards a draft only after confirmation; committed operations bypass it.
        form.FormClosing+=(_,e)=>{if(!approvedClose&&!Leave())e.Cancel=true;};
        Populate();form.ShowDialog();
    }
    private static void ShowDiagnostics(EawZoneAssignmentPlan plan,string working)
    {
        using var form=Window("Zone Manager — Model diagnostics (read only)");var tabs=new TabControl{Dock=DockStyle.Fill};
        void Add(string title,object? value)
        {
            var tab=new TabPage(title);var grid=Grid();grid.ReadOnly=true;grid.Columns.Add("path","Source path");grid.Columns.Add("value","Resolved declaration");
            using var doc=JsonDocument.Parse(JsonSerializer.Serialize(value));
            void Visit(JsonElement e,string p){if(e.ValueKind==JsonValueKind.Object){foreach(var q in e.EnumerateObject())Visit(q.Value,p+"/"+q.Name);}else if(e.ValueKind==JsonValueKind.Array){int i=0;foreach(var q in e.EnumerateArray())Visit(q,p+"/"+i++);}else grid.Rows.Add(p,e.ValueKind==JsonValueKind.String?e.GetString():e.GetRawText());}
            Visit(doc.RootElement,title);tab.Controls.Add(grid);tabs.TabPages.Add(tab);
        }
        if(!string.IsNullOrWhiteSpace(working))Add("Plant declarations",A.Fields(working));
        Add("AHU",new{Ventilation=plan.Systems?.Ventilation,Rlt=plan.Systems?.Rlt});Add("External renewables",new{Solar=plan.Systems?.SolarThermal,PV=plan.Systems?.Photovoltaic,Battery=plan.Systems?.Battery});Add("Resolved ownership",plan.BuildingOwnershipView);
        try{Add("Service dispatch",string.IsNullOrWhiteSpace(working)?PhysicalGraphExecution.Describe(plan):PhysicalGraphExecution.DescribeSaved(plan,working));}catch(Exception ex){Add("Service dispatch",new{Status="Unresolved",Reason=ex.Message});}
        var bar=Bar();var close=Button("Close");close.DialogResult=DialogResult.Cancel;bar.Controls.Add(close);form.Controls.Add(tabs);form.Controls.Add(bar);form.CancelButton=close;form.ShowDialog();
    }
    private static double Number(object? x,string label)
    {
        var s=Convert.ToString(x,CultureInfo.CurrentCulture);if((double.TryParse(s,NumberStyles.Float,CultureInfo.CurrentCulture,out var d)||double.TryParse(s,NumberStyles.Float,CultureInfo.InvariantCulture,out d))&&double.IsFinite(d))return d;throw new ArgumentException("Supply a finite "+label+".");
    }
    static string? NewPlant(EawZoneAssignmentPlan plan)
    {
        if(plan.Rows.Count>1)return NewShared(plan);
        var choices=ConventionalPlantDraft.Choices(plan);if(choices.Count==0)throw new InvalidOperationException("No admitted conventional equipment for this zone profile.");
        using var f=Window("Create conventional heating / DHW plant");
        var draft=new ConventionalPlantDraft{EquipmentTechnology=choices[0]};
        var props=new PropertyGrid{Dock=DockStyle.Fill,SelectedObject=draft,HelpVisible=true};
        var kind=new ComboBox{Dock=DockStyle.Top,DropDownStyle=ComboBoxStyle.DropDownList};foreach(var item in choices)kind.Items.Add(ConventionalPlantDraft.Label(item));kind.SelectedIndex=0;
        kind.SelectedIndexChanged+=(_,_)=>{draft.EquipmentTechnology=choices[kind.SelectedIndex];props.Refresh();};
        var notice=new Label{Dock=DockStyle.Top,Height=64,Text="Select physical technology, declare assessment and applicable climate inputs. Base equipment is locked to the supported operator; inspect all rows before saving. Blank optional fields retain their source defaults."};
        var bar=Bar();var ok=Button("Review plant");var cancel=Button("Cancel");cancel.DialogResult=DialogResult.Cancel;bar.Controls.AddRange(new Control[]{ok,cancel});f.Controls.Add(props);f.Controls.Add(kind);f.Controls.Add(notice);f.Controls.Add(bar);f.CancelButton=cancel;string? result=null;
        ok.Click+=(_,_)=>{try{result=draft.Build(plan);f.DialogResult=DialogResult.OK;}catch(Exception ex){Error(ex);}};
        return f.ShowDialog()==DialogResult.OK?result:null;
    }

    static string? NewRemainingPlant(string title,object draft,Func<string> build)
    {
        using var f=Window(title);var props=new PropertyGrid{Dock=DockStyle.Fill,SelectedObject=draft,HelpVisible=true};var bar=Bar();var ok=Button("Review plant");var cancel=Button("Cancel");cancel.DialogResult=DialogResult.Cancel;bar.Controls.AddRange(new Control[]{ok,cancel});f.Controls.Add(props);f.Controls.Add(bar);f.CancelButton=cancel;string? result=null;ok.Click+=(_,_)=>{try{result=build();f.DialogResult=DialogResult.OK;}catch(Exception ex){Error(ex);}};return f.ShowDialog()==DialogResult.OK?result:null;
    }
    static string? NewLocalPlant(EawZoneAssignmentPlan plan,LocalPlantDraft.Topology initial=LocalPlantDraft.Topology.GroundwaterHeatPump)
    {
        using var f=Window("Create local heat pump / renewable plant");
        var draft=new LocalPlantDraft{Technology=initial};var props=new PropertyGrid{Dock=DockStyle.Fill,SelectedObject=draft,HelpVisible=true};
        var notice=new Label{Dock=DockStyle.Top,Height=74,Padding=new Padding(8),Text="Fixed supported local topologies; complete the applicable physical ratings only. Climate classes are independent source declarations (counts or hourly standard-time CSV). Base equipment characteristics are locked; review all declarations before saving. PV storage dispatch is not qualified."};
        var bar=Bar();var ok=Button("Review plant");var cancel=Button("Cancel");cancel.DialogResult=DialogResult.Cancel;bar.Controls.AddRange(new Control[]{ok,cancel});f.Controls.Add(props);f.Controls.Add(notice);f.Controls.Add(bar);f.CancelButton=cancel;string? result=null;
        ok.Click+=(_,_)=>{try{result=draft.Build(plan);f.DialogResult=DialogResult.OK;}catch(Exception ex){Error(ex);}};
        return f.ShowDialog()==DialogResult.OK?result:null;
    }
    static string? CylinderDraft(EawZoneAssignmentPlan plan,string text,string id,bool replace)
    {
        var g=IndependentPlantAuthoring.DeclaredGroups(text).Single(x=>x.Owner.BuildingEquipment.Any(e=>e.Kind=="Storage"&&e.Id==id));
        var zones=plan.Rows.Where(z=>g.Emissions.Any(e=>e.Id.Value==z.ZoneId)).ToArray();
        var b=g.Physical.DhwStorage;using var f=Window(replace?"Replace indirect DHW cylinder":"Edit indirect DHW cylinder");
        var top=Bar(DockStyle.Top);var volume=new TextBox{Width=100,Text=g.Physical.DhwNetwork.StorageVolumeLitres!.Value.ToString("R",CultureInfo.InvariantCulture)};
        var location=new ComboBox{Width=140,DropDownStyle=ComboBoxStyle.DropDownList};location.Items.AddRange(new object[]{H5056PipeLocation.Conditioned,H5056PipeLocation.Unconditioned});location.SelectedItem=g.Physical.DhwNetwork.StorageLocation;
        var host=new ComboBox{Width=220,DropDownStyle=ComboBoxStyle.DropDownList};host.Items.Add("None (unconditioned)");foreach(var z in zones)host.Items.Add(z.ZoneName);host.SelectedIndex=b.HeatRecipient is ZoneId r?Array.FindIndex(zones,z=>z.ZoneId==r.Value)+1:0;
        top.Controls.AddRange(new Control[]{new Label{Text="Volume [L]",AutoSize=true},volume,new Label{Text="Location",AutoSize=true},location,new Label{Text="Heat recipient",AutoSize=true},host});
        location.SelectedIndexChanged+=(_,_)=>{host.Enabled=(H5056PipeLocation)location.SelectedItem! == H5056PipeLocation.Conditioned;if(!host.Enabled)host.SelectedIndex=0;};host.Enabled=g.Physical.DhwNetwork.StorageLocation==H5056PipeLocation.Conditioned;if(!host.Enabled)host.SelectedIndex=0;
        var grid=Grid();grid.Columns.Add("zone","Served zone");grid.Columns[0].ReadOnly=true;grid.Columns.Add("share","Storage loss share [0–1]");
        foreach(var z in zones)grid.Rows.Add(z.ZoneName,b.Shares.Single(x=>x.ZoneId.Value==z.ZoneId).Fraction.ToString("R",CultureInfo.InvariantCulture));
        var bar=Bar();var accept=Button(replace?"Stage replacement":"Stage changes");var cancel=Button("Cancel");cancel.DialogResult=DialogResult.Cancel;bar.Controls.AddRange(new Control[]{accept,cancel});f.Controls.Add(grid);f.Controls.Add(top);f.Controls.Add(bar);f.CancelButton=cancel;
        string? result=null;accept.Click+=(_,_)=>{try{if(!grid.EndEdit())return;
            var boundary=new B.ComponentBoundary(zones.Select((z,i)=>new J.Share(new ZoneId(z.ZoneId),Number(grid.Rows[i].Cells[1].Value,"storage loss share"))).ToArray(),host.SelectedIndex>0?new ZoneId(zones[host.SelectedIndex-1].ZoneId):null,"User-declared cylinder loss allocation");
            result=IndependentPlantAuthoring.ConfigureCylinder(plan,text,id,Number(volume.Text,"volume"),(H5056PipeLocation)location.SelectedItem!,boundary,replace);f.DialogResult=DialogResult.OK;
        }catch(Exception ex){Error(ex);}};return f.ShowDialog()==DialogResult.OK?result:null;
    }
    static string? ReassignPlants(EawZoneAssignmentPlan plan,string text)
    {
        var groups=IndependentPlantAuthoring.Parse(text).Groups;using var f=Window("Reassign existing heating + DHW plants");
        var grid=Grid();grid.Columns.Add("zone","Zone");grid.Columns[0].ReadOnly=true;var col=new DataGridViewComboBoxColumn{Name="plant",HeaderText="Connected plant"};
        var labels=groups.Select((g,i)=>$"Plant {i+1:00} · {g.Generator.Fuel}").ToArray();foreach(var label in labels)col.Items.Add(label);grid.Columns.Add(col);
        foreach(var z in plan.Rows){var i=Enumerable.Range(0,groups.Count).Single(j=>groups[j].Emissions.Any(e=>e.Id.Value==z.ZoneId));grid.Rows.Add(z.ZoneName,labels[i]);}
        var bar=Bar();var accept=Button("Review allocations…");var cancel=Button("Cancel");cancel.DialogResult=DialogResult.Cancel;bar.Controls.AddRange(new Control[]{accept,cancel});f.Controls.Add(grid);f.Controls.Add(new Label{Dock=DockStyle.Top,Height=55,Text="Reassign complete heating and DHW paths. Equipment ratings stay unchanged. Empty plants are retired only after confirmation; at least two nonempty plants must remain."});f.Controls.Add(bar);f.CancelButton=cancel;string? result=null;
        accept.Click+=(_,_)=>{try{if(!grid.EndEdit())return;var assignments=plan.Rows.Select((z,i)=>(z.ZoneId,Plant:Array.IndexOf(labels,Convert.ToString(grid.Rows[i].Cells[1].Value,CultureInfo.InvariantCulture)))).ToDictionary(x=>x.ZoneId,x=>x.Plant,StringComparer.Ordinal);
            var used=assignments.Values.ToHashSet();if(used.Contains(-1)||used.Count<2)throw new ArgumentException("At least two remaining nonempty independent plants are required.");
            if(used.Count<groups.Count&&MessageBox.Show(f,"Retire all equipment of unassigned plants? This also removes their generators, circuits and cylinders on Apply.","Confirm retirement",MessageBoxButtons.YesNo,MessageBoxIcon.Warning)!=DialogResult.Yes)return;
            var allocations=new Dictionary<int,IndependentPlantAuthoring.LossAllocation>();
            foreach(var i in used.OrderBy(x=>x)){
                var g=groups[i];var zones=plan.Rows.Where(z=>assignments[z.ZoneId]==i).ToArray();if(g.Emissions.Select(e=>e.Id.Value).ToHashSet().SetEquals(zones.Select(z=>z.ZoneId)))continue;
                using var a=Window(labels[i]+" — loss allocations");var shares=Grid();shares.Columns.Add("zone","Zone");shares.Columns[0].ReadOnly=true;shares.Columns.Add("h","Heating [0–1]");shares.Columns.Add("d","DHW [0–1]");shares.Columns.Add("s","Storage [0–1]");var old=new[]{g.Physical.HeatingCircuit,g.Physical.DhwCircuit,g.Physical.DhwStorage};
                string Existing(B.ComponentBoundary b,string id)=>b.Shares.FirstOrDefault(x=>x.ZoneId.Value==id)?.Fraction.ToString("R",CultureInfo.InvariantCulture)??"";
                foreach(var z in zones)shares.Rows.Add(z.ZoneName,Existing(old[0],z.ZoneId),Existing(old[1],z.ZoneId),Existing(old[2],z.ZoneId));
                var hosts=Bar(DockStyle.Top);var combos=new List<ComboBox>();for(int j=0;j<3;j++){var c=new ComboBox{Width=180,DropDownStyle=ComboBoxStyle.DropDownList};c.Items.Add("None (unconditioned)");foreach(var z in zones)c.Items.Add(z.ZoneName);c.SelectedIndex=old[j].HeatRecipient is ZoneId r?Array.FindIndex(zones,z=>z.ZoneId==r.Value)+1:0;hosts.Controls.Add(new Label{AutoSize=true,Text=new[]{"Heating host","DHW host","Storage host"}[j]});hosts.Controls.Add(c);combos.Add(c);}
                var buttons=Bar();var ok=Button("Confirm allocations");var abort=Button("Cancel");abort.DialogResult=DialogResult.Cancel;buttons.Controls.AddRange(new Control[]{ok,abort});a.Controls.Add(shares);a.Controls.Add(hosts);a.Controls.Add(buttons);a.CancelButton=abort;
                ok.Click+=(_,_)=>{try{if(!shares.EndEdit())return;B.ComponentBoundary Boundary(int j){var values=zones.Select((z,k)=>new J.Share(new ZoneId(z.ZoneId),Number(shares.Rows[k].Cells[j+1].Value,"loss share"))).ToArray();if(values.Any(x=>x.Fraction<0)||Math.Abs(values.Sum(x=>x.Fraction)-1)>1e-8)throw new ArgumentException("Each share column must sum to one.");return new(values,combos[j].SelectedIndex>0?new ZoneId(zones[combos[j].SelectedIndex-1].ZoneId):null,"User-declared reassigned plant losses");}allocations[i]=new(Boundary(0),Boundary(1),Boundary(2));a.DialogResult=DialogResult.OK;}catch(Exception ex){Error(ex);}};
                if(a.ShowDialog(f)!=DialogResult.OK)return;
            }
            result=IndependentPlantAuthoring.Reassign(plan,text,assignments,allocations);f.DialogResult=DialogResult.OK;
        }catch(Exception ex){Error(ex);}};return f.ShowDialog()==DialogResult.OK?result:null;
    }
    static string? SplitPlant(EawZoneAssignmentPlan plan,string text)
    {
        var choices=IndependentPlantAuthoring.DeclaredGroups(text).Select((g,i)=>(Group:g,Index:i)).Where(x=>IndependentPlantAuthoring.CanSplit(x.Group)).ToArray();
        if(choices.Length==0)return null;
        using var f=Window("Add independent heating / DHW plant");
        var group=new ComboBox{Dock=DockStyle.Top,DropDownStyle=ComboBoxStyle.DropDownList};
        foreach(var c in choices)group.Items.Add($"Plant {c.Index+1} · {c.Group.Generator.Fuel} · {c.Group.Emissions.Count} zones");
        var list=new CheckedListBox{Dock=DockStyle.Fill,CheckOnClick=true};var ids=new List<string>();
        void Fill(){list.Items.Clear();ids.Clear();foreach(var z in choices[group.SelectedIndex].Group.Emissions){ids.Add(z.Id.Value);list.Items.Add(plan.Rows.Single(r=>r.ZoneId==z.Id.Value).ZoneName);}}
        group.SelectedIndexChanged+=(_,_)=>Fill();group.SelectedIndex=0;
        var bar=Bar();var ok=Button("Configure new plant");var cancel=Button("Cancel");cancel.DialogResult=DialogResult.Cancel;bar.Controls.AddRange(new Control[]{ok,cancel});
        f.Controls.Add(list);f.Controls.Add(group);f.Controls.Add(new Label{Dock=DockStyle.Top,Height=74,Text="Select zones to connect to the new independent plant. At least one zone must remain in each plant. Existing equipment ratings, IDs and zone emitters stay unchanged; explicitly review new loss allocations for the retained plant. No shared or parallel generator dispatch."});f.Controls.Add(bar);f.CancelButton=cancel;
        string? result=null;
        ok.Click+=(_,_)=>{try{
            var choice=choices[group.SelectedIndex];var moved=list.CheckedIndices.Cast<int>().Select(i=>ids[i]).ToHashSet(StringComparer.Ordinal);
            if(moved.Count==0||ids.Count-moved.Count==0)throw new ArgumentException("Each plant requires at least one zone.");
            var added=NewShared(plan with{Rows=plan.Rows.Where(r=>moved.Contains(r.ZoneId)).ToArray()});if(added is null)return;
            var retained=plan.Rows.Where(r=>ids.Contains(r.ZoneId)&&!moved.Contains(r.ZoneId)).ToArray();
            using var alloc=Window("Retained plant — review physical loss allocations");
            var grid=Grid();grid.Columns.Add("zone","Retained zone");grid.Columns[0].ReadOnly=true;grid.Columns.Add("h","Heating share [0–1]");grid.Columns.Add("d","DHW share [0–1]");grid.Columns.Add("s","Storage share [0–1]");
            foreach(var z in retained)grid.Rows.Add(z.ZoneName,"","","");
            var recipients=Bar(DockStyle.Top);var hosts=new List<ComboBox>();
            foreach(var label in new[]{"Heating loss recipient","DHW loss recipient","Storage loss recipient"}){var c=new ComboBox{Width=240,DropDownStyle=ComboBoxStyle.DropDownList};c.Items.Add("None (unconditioned)");foreach(var z in retained)c.Items.Add(z.ZoneName);c.SelectedIndex=0;recipients.Controls.Add(new Label{Text=label,AutoSize=true});recipients.Controls.Add(c);hosts.Add(c);}
            var buttons=Bar();var accept=Button("Stage independent plant");var abort=Button("Cancel");abort.DialogResult=DialogResult.Cancel;buttons.Controls.AddRange(new Control[]{accept,abort});alloc.Controls.Add(grid);alloc.Controls.Add(recipients);alloc.Controls.Add(buttons);alloc.CancelButton=abort;
            accept.Click+=(_,_)=>{try{
                if(!grid.EndEdit())throw new InvalidOperationException("Finish editing the allocations.");
                B.ComponentBoundary Boundary(int index)=>new(retained.Select((z,i)=>new J.Share(new ZoneId(z.ZoneId),Number(grid.Rows[i].Cells[index+1].Value,"zone share"))).ToArray(),hosts[index].SelectedIndex==0?null:new ZoneId(retained[hosts[index].SelectedIndex-1].ZoneId),"User-declared retained plant allocations");
                result=IndependentPlantAuthoring.Split(plan,text,choice.Index,added,Boundary(0),Boundary(1),Boundary(2));alloc.DialogResult=DialogResult.OK;
            }catch(Exception ex){Error(ex);}};
            if(alloc.ShowDialog(f)==DialogResult.OK)f.DialogResult=DialogResult.OK;
        }catch(Exception ex){Error(ex);}};
        return f.ShowDialog()==DialogResult.OK?result:null;
    }
    static string? NewIndependent(EawZoneAssignmentPlan plan)
    {
        using var f=Window("Independent plants — assign each zone to one group");
        var info=new Label{Dock=DockStyle.Top,Height=54,Text="Each group requires one or more residential zones, its own heat source, circuits and cylinder. Shared devices across independent groups are not admitted. Mixed reference allocation is an explicit engineering choice."};
        var grid=Grid();grid.Columns.Add("zone","Zone");grid.Columns[0].ReadOnly=true;
        var group=new DataGridViewComboBoxColumn{Name="group",HeaderText="Plant group"};
        for(int i=1;i<=plan.Rows.Count;i++)group.Items.Add(i.ToString(CultureInfo.InvariantCulture));grid.Columns.Add(group);
        foreach(var z in plan.Rows)grid.Rows.Add(z.ZoneName+" ("+z.ZoneId+")",null);
        var bar=Bar();var ok=Button("Configure each group");var cancel=Button("Cancel");var referenceAllocation=new CheckBox{Text="Service-owned engineering reference allocation (nonstatutory)",AutoSize=true};cancel.DialogResult=DialogResult.Cancel;bar.Controls.AddRange(new Control[]{ok,cancel,referenceAllocation});f.Controls.Add(grid);f.Controls.Add(info);f.Controls.Add(bar);f.CancelButton=cancel;string? result=null;
        ok.Click+=(_,_)=>{try{
            if(!grid.EndEdit())throw new InvalidOperationException("Finish editing the group assignment.");
            var selected=plan.Rows.Select((z,i)=>(Zone:z,Group:Convert.ToString(grid.Rows[i].Cells[1].Value,CultureInfo.InvariantCulture))).ToArray();
            if(selected.Any(z=>string.IsNullOrWhiteSpace(z.Group)))throw new ArgumentException("Assign all zones.");
            var groups=selected.GroupBy(z=>z.Group).OrderBy(g=>int.Parse(g.Key!,CultureInfo.InvariantCulture)).ToArray();
            if(groups.Length<2)throw new ArgumentException("At least two nonempty independent groups are required.");
            var texts=new List<string>();foreach(var g in groups){var text=NewShared(plan with{Rows=g.Select(z=>z.Zone).ToArray()},true);if(text is null)return;texts.Add(text);}
            result=IndependentPlantAuthoring.Create(plan,texts,referenceAllocation.Checked);f.DialogResult=DialogResult.OK;
        }catch(Exception ex){Error(ex);}};
        return f.ShowDialog()==DialogResult.OK?result:null;
    }
    static string? NewShared(EawZoneAssignmentPlan plan,bool allowHeatPump=false,bool heatPumpOnly=false)
    {
        using var f=Window("Create shared heating + DHW plant");var top=Bar(DockStyle.Top);var type=new ComboBox{Width=300,DropDownStyle=ComboBoxStyle.DropDownList};
        var choices=new List<(string Name,Func<object> Create)>();
        if(!heatPumpOnly){choices.Add(("Gas condensing boiler + cylinder",()=>new SharedPlantDraft(SharedPlantDraft.Boiler.GasCondensing)));choices.Add(("Pellet boiler + cylinder",()=>new SharedPlantDraft(SharedPlantDraft.Boiler.PelletLowTemperature)));}
        if(allowHeatPump&&plan.Rows.All(z=>z.UseProfileId=="WG_1_2"))choices.Add(("Heat pump + cylinder",()=>new SharedHeatPumpDraft()));
        foreach(var choice in choices)type.Items.Add(choice.Name);type.SelectedIndex=0;top.Controls.Add(type);top.Controls.Add(new Label{Text="Declare lengths, ratings and allocations; zero means absent pipes. Changing technology resets the draft.",AutoSize=true});
        object draft=choices[0].Create();var props=new PropertyGrid{Dock=DockStyle.Fill,SelectedObject=draft,HelpVisible=true};type.SelectedIndexChanged+=(_,_)=>{draft=choices[type.SelectedIndex].Create();props.SelectedObject=draft;};
        string Source()=>draft is SharedHeatPumpDraft hpDraft?hpDraft.Source:((SharedPlantDraft)draft).Source;
        var split=new SplitContainer{Dock=DockStyle.Fill,Orientation=Orientation.Vertical,Width=950,SplitterDistance=450};split.Panel1.Controls.Add(props);var allocation=Grid();allocation.Columns.Add("zone","Served zone ID");allocation.Columns[0].ReadOnly=true;allocation.Columns.Add("h","Heating share [0–1]");allocation.Columns.Add("d","DHW share [0–1]");allocation.Columns.Add("s","Storage share [0–1]");foreach(var z in plan.Rows)allocation.Rows.Add(z.ZoneId,"","","");
        var recipients=new FlowLayoutPanel{Dock=DockStyle.Bottom,FlowDirection=FlowDirection.TopDown,AutoSize=true,WrapContents=false,Padding=new Padding(5)};var hosts=new List<ComboBox>();foreach(var label in new[]{"Heating pipe heat recipient","DHW pipe heat recipient","Storage heat recipient"}){var c=new ComboBox{Width=350,DropDownStyle=ComboBoxStyle.DropDownList};c.Items.Add("None (unconditioned)");foreach(var z in plan.Rows)c.Items.Add(z.ZoneId);c.SelectedIndex=0;recipients.Controls.Add(new Label{Text=label,AutoSize=true});recipients.Controls.Add(c);hosts.Add(c);}
        split.Panel2.Controls.Add(allocation);split.Panel2.Controls.Add(recipients);var bar=Bar();var ok=Button("Review plant");var cancel=Button("Cancel");cancel.DialogResult=DialogResult.Cancel;bar.Controls.AddRange(new Control[]{ok,cancel});f.Controls.Add(split);f.Controls.Add(top);f.Controls.Add(bar);f.CancelButton=cancel;string? result=null;
        ok.Click+=(_,_)=>{try{if(!allocation.EndEdit())throw new InvalidOperationException("Finish editing the shares.");B.ComponentBoundary Boundary(int index)=>new(allocation.Rows.Cast<DataGridViewRow>().Select(r=>new J.Share(new ZoneId((string)r.Cells[0].Value!),Number(r.Cells[index+1].Value,"zone share"))).ToArray(),hosts[index].SelectedIndex==0?null:new ZoneId((string)hosts[index].SelectedItem!),Source());result=draft is SharedHeatPumpDraft hpDraft?hpDraft.Build(plan,Boundary(0),Boundary(1),Boundary(2)):((SharedPlantDraft)draft).Build(plan,Boundary(0),Boundary(1),Boundary(2));f.DialogResult=DialogResult.OK;}catch(Exception ex){Error(ex);}};
        return f.ShowDialog()==DialogResult.OK?result:null;
    }
}
#endif
