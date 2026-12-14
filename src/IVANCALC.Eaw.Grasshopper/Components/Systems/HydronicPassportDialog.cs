#if !GRASSHOPPER_STUBS
using System.Globalization;
using System.Text.Json.Nodes;
using System.Windows.Forms;
using IVANCALC.Eaw.Grasshopper.Runtime;
using A=IVANCALC.Eaw.Grasshopper.Runtime.Generation.StaticHydronicAuthoring;

namespace IVANCALC.Eaw.Grasshopper.Components;

/// <summary>One transactional equipment editor. Columns expose the existing typed static
/// contract; no calculation values, schedules, or coefficients are fabricated.</summary>
internal static class HydronicPassportDialog
{
    private sealed record Field(string Path,string Caption,string Kind="number",string[]? Choices=null);
    public static void Edit(ZoneManagerComponent owner)
    {
        var old=A.Parse(owner.StaticHydronicEquipmentText);
        var root=JsonNode.Parse(old is null?"{\"FluidEvidence\":\"\",\"WaterCapacityKwhM3K\":null,\"Mode\":\"Sequential\",\"Circuits\":[],\"Terminals\":[],\"Tanks\":[]}":A.Save(old))!.AsObject();
        var zones=owner.EnvironmentZoneChoices();var graph=owner.ActiveMultiEmitterGraph();var tanks=owner.ActivePhysicalStorage()?.Units??[];
        Field E(string path="Evidence")=>new(path,"Source evidence","text");
        Field B(string path,string label)=>new(path,label,"bool",new[]{"true","false"});
        Field ID(string path,string label,string[] choices)=>new(path,label,"text",choices);
        Field N(string path,string label)=>new(path,label);
        Field[] Ambient(string p)=>new[]{ID(p+"ZoneId","Ambient zone",zones),N(p+"ExternalCelsius","External ambient [°C]"),N(p+"ConvectiveFraction","Convective fraction")};
        Field[] Pipe(string p)=>new[]{new Field(p+"Id","Pipe ID","text"),N(p+"LengthMetres","Length [m]"),N(p+"LinearUaWPerMK","Linear UA [W/(m·K)]"),E(p+"Evidence")}.Concat(Ambient(p+"Ambient.")).ToArray();
        var defs=new (string Key,string Title,Field[] Fields)[]{
            ("Circuits","Circuit & distribution",new[]{ID("Id","Circuit ID",graph.Circuits.Select(c=>c.Id).ToArray()),N("MinSupply","Minimum supply [°C]"),N("MaxSupply","Maximum supply [°C]"),B("Mixer","Mixer installed"),B("ColdHeaderProtected","Cold header protected"),E(),new Field("Priority","Priority","integer"),ID("Method","Supply method",Enum.GetNames<IVANCALC.Eaw.Grasshopper.Runtime.Generation.Physical.GeneratorSupplyMethod>()),N("Distribution.MinimumGeneratorCelsius","Minimum generator [°C]"),N("Distribution.MaximumGeneratorCelsius","Maximum generator [°C]"),B("Distribution.ColdPipesProtected","Cold pipes protected"),E("Distribution.Evidence")}.Concat(Pipe("Distribution.Supply.")).Concat(Pipe("Distribution.Return.")).Concat(new[]{new Field("Distribution.Pump.Id","Pump ID","text"),N("Distribution.Pump.DesignFlowM3h","Design flow [m³/h]"),N("Distribution.Pump.DesignPressurePa","Design pressure [Pa]"),N("Distribution.Pump.Efficiency","Efficiency [0–1]"),N("Distribution.Pump.MotorLossFractionToFluid","Motor losses to fluid [0–1]")}).Concat(Ambient("Distribution.Pump.Location.")).ToArray()),
            ("Terminals","Emitter operation",new[]{ID("TemplateId","Emitter template",graph.Terminals.Select(t=>t.Id).ToArray()),E(),N("Exponent","Emission exponent"),N("DewMargin","Dew margin [K]"),N("AvailableFraction","Available capacity [0–1]"),N("Duty","Duty fraction [0–1]")}),
            ("Tanks","Storage hydraulics",new[]{ID("Id","Storage ID",tanks.Select(t=>t.Id).ToArray()),N("ChargeOutletCelsius","Charge outlet [°C]"),ID("Ambient.ZoneId","Ambient zone",zones),N("Ambient.ExternalCelsius","External ambient [°C]"),E("Ambient.Evidence"),N("ConvectiveFraction","Convective fraction"),E(),new Field("Priority","Priority","integer"),N("PrimaryKgPerHour","Simultaneous primary flow [kg/h]"),N("SequentialFlow.PrimaryMassFlowKgPerHour","Sequential primary flow [kg/h]"),N("SequentialFlow.ChargeHours","Charge duration [h]")}),
            ("Branches","Simultaneous branch limits",new[]{ID("TankId","Storage ID",tanks.Select(t=>t.Id).ToArray()),ID("Id","Circuit ID",graph.Circuits.Select(c=>c.Id).ToArray()),N("MaxTankKgPerHour","Maximum flow [kg/h]")}),
            ("SequentialBranches","Sequential branch schedule",new[]{ID("TankId","Storage ID",tanks.Select(t=>t.Id).ToArray()),ID("Id","Circuit ID",graph.Circuits.Select(c=>c.Id).ToArray()),N("Hours","Discharge duration [h]"),N("MaxTankMassFlowKgPerHour","Maximum flow [kg/h]")})};
        root["Branches"]=new JsonArray();root["SequentialBranches"]=new JsonArray();
        foreach(var tank in root["Tanks"]!.AsArray())
        {
            void CopyBranches(JsonNode? source,string key){if(source is not JsonArray array)return;foreach(var branch in array){var copy=branch!.DeepClone().AsObject();copy["TankId"]=tank!["Id"]!.GetValue<string>();root[key]!.AsArray().Add(copy);}}
            CopyBranches(tank?["Branches"],"Branches");CopyBranches(tank?["SequentialFlow"]?["Branches"],"SequentialBranches");
        }
        using var form=new Form{Text="Zone Manager — D9 physical hydronic passports",Width=1220,Height=660,StartPosition=FormStartPosition.CenterScreen,MinimizeBox=false};
        var header=new TableLayoutPanel{Dock=DockStyle.Top,Height=110,ColumnCount=2,RowCount=4};
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,170));header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        header.Controls.Add(new Label{Text="Fluid provenance",Dock=DockStyle.Fill},0,0);
        var evidence=new TextBox{Text=root["FluidEvidence"]?.GetValue<string>()??"",Dock=DockStyle.Fill};header.Controls.Add(evidence,1,0);
        header.Controls.Add(new Label{Text="Fluid capacity [kWh/(m³·K)]",Dock=DockStyle.Fill},0,1);var water=new TextBox{Text=root["WaterCapacityKwhM3K"]?.ToJsonString()??"",Dock=DockStyle.Fill};header.Controls.Add(water,1,1);
        header.Controls.Add(new Label{Text="Storage operation",Dock=DockStyle.Fill},0,2);var mode=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,Dock=DockStyle.Fill};mode.Items.AddRange(Enum.GetNames<IVANCALC.Eaw.Grasshopper.Runtime.Generation.CanonicalHour.Execution>());mode.SelectedItem=root["Mode"]!.GetValue<string>();header.Controls.Add(mode,1,2);
        var instructions=new Label{Text="Every connected circuit, emitter template and storage requires a passport. Optional distribution and branch groups may be left blank. No hourly boundary data are inferred.",Dock=DockStyle.Fill};header.Controls.Add(instructions,0,3);header.SetColumnSpan(instructions,2);
        var tabs=new TabControl{Dock=DockStyle.Fill};var grids=new Dictionary<string,DataGridView>();
        foreach(var d in defs)
        {
            var page=new TabPage(d.Title);var grid=new DataGridView{Dock=DockStyle.Fill,AllowUserToAddRows=true,AllowUserToDeleteRows=true,AutoSizeRowsMode=DataGridViewAutoSizeRowsMode.AllCells,SelectionMode=DataGridViewSelectionMode.RowHeaderSelect};
            foreach(var f in d.Fields)
            {
                DataGridViewColumn col;
                if(f.Choices is not null){var combo=new DataGridViewComboBoxColumn();combo.Items.Add("");foreach(var c in f.Choices.Distinct())combo.Items.Add(c);col=combo;}
                else col=new DataGridViewTextBoxColumn();
                col.Name=f.Path;col.HeaderText=f.Caption;col.Width=f.Kind=="text"?195:150;grid.Columns.Add(col);
            }
            foreach(var obj in root[d.Key]!.AsArray())
            {
                var index=grid.Rows.Add();for(int i=0;i<d.Fields.Length;i++)
                {
                    var f=d.Fields[i];JsonNode? val=obj;foreach(var part in f.Path.Split('.'))val=val?[part];
                    if(val is null)continue;var text=f.Kind=="text"?val.GetValue<string>():val.ToJsonString();
                    if(grid.Columns[i] is DataGridViewComboBoxColumn combo&&!combo.Items.Contains(text))combo.Items.Add(text);grid.Rows[index].Cells[i].Value=text;
                }
            }
            grids.Add(d.Key,grid);page.Controls.Add(grid);tabs.TabPages.Add(page);
        }
        var bottom=new FlowLayoutPanel{Dock=DockStyle.Bottom,Height=45,FlowDirection=FlowDirection.RightToLeft};
        var cancel=new Button{Text="Cancel",DialogResult=DialogResult.Cancel,Width=100};var apply=new Button{Text="Apply",Width=100};bottom.Controls.Add(cancel);bottom.Controls.Add(apply);
        apply.Click+=(_,_)=>{
            try
            {
                var next=new JsonObject{["FluidEvidence"]=evidence.Text.Trim(),["WaterCapacityKwhM3K"]=double.Parse(water.Text,CultureInfo.InvariantCulture),["Mode"]=Convert.ToString(mode.SelectedItem)};
                foreach(var d in defs)
                {
                    var grid=grids[d.Key];grid.EndEdit();var list=new JsonArray();
                    foreach(DataGridViewRow row in grid.Rows)
                    {
                        if(row.IsNewRow)continue;var item=new JsonObject();
                        for(int i=0;i<d.Fields.Length;i++)
                        {
                            var f=d.Fields[i];var raw=Convert.ToString(row.Cells[i].Value)?.Trim();if(string.IsNullOrEmpty(raw))continue;
                            JsonNode value=f.Kind switch {"text"=>JsonValue.Create(raw)!,"bool"=>JsonValue.Create(bool.Parse(raw))!,"integer"=>JsonValue.Create(int.Parse(raw,CultureInfo.InvariantCulture))!,_=>JsonValue.Create(double.Parse(raw,CultureInfo.InvariantCulture))!};
                            var path=f.Path.Split('.');var parent=item;foreach(var part in path.Take(path.Length-1)){if(parent[part] is null)parent[part]=new JsonObject();parent=parent[part]!.AsObject();}parent[path[^1]]=value;
                        }
                        if(item.Count>0)list.Add(item);
                    }
                    next[d.Key]=list;
                }
                foreach(var t in next["Tanks"]!.AsArray())
                {
                    var tank=t!.AsObject();var id=tank["Id"]?.GetValue<string>();
                    if(tank["Ambient"] is JsonObject ambient)ambient["StorageId"]=id;
                    JsonArray Take(string key){var result=new JsonArray();foreach(var node in next[key]!.AsArray().Where(x=>x?["TankId"]?.GetValue<string>()==id)){var branch=node!.DeepClone().AsObject();branch.Remove("TankId");result.Add(branch);}return result;}
                    var sim=Take("Branches");var seq=Take("SequentialBranches");
                    if(sim.Count>0||tank["PrimaryKgPerHour"] is not null)tank["Branches"]=sim;
                    if(seq.Count>0||tank["SequentialFlow"] is not null){if(tank["SequentialFlow"] is null)tank["SequentialFlow"]=new JsonObject();tank["SequentialFlow"]!["Branches"]=seq;}
                }
                var ids=next["Tanks"]!.AsArray().Select(x=>x?["Id"]?.GetValue<string>()).ToHashSet();
                foreach(var key in new[]{"Branches","SequentialBranches"}){if(next[key]!.AsArray().Any(x=>!ids.Contains(x?["TankId"]?.GetValue<string>())))throw new InvalidOperationException("Branch has no storage passport.");next.Remove(key);}
                owner.SetStaticHydronic(next.ToJsonString());form.DialogResult=DialogResult.OK;form.Close();
            }
            catch(Exception ex) when(ex is InvalidOperationException or ArgumentException or FormatException or OverflowException or System.Text.Json.JsonException){MessageBox.Show(form,ex.Message,"Equipment validation",MessageBoxButtons.OK,MessageBoxIcon.Warning);}
        };
        form.Controls.Add(tabs);form.Controls.Add(header);form.Controls.Add(bottom);form.CancelButton=cancel;form.ShowDialog();
    }
}
#endif
