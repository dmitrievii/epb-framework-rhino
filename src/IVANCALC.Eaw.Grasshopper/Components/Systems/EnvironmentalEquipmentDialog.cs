#if !GRASSHOPPER_STUBS
using System.Globalization;
using System.Text.Json.Nodes;
using System.Windows.Forms;
using IVANCALC.Eaw.Grasshopper.Runtime;
using A=IVANCALC.Eaw.Grasshopper.Runtime.Generation.StaticEnvironmentalAuthoring;

namespace IVANCALC.Eaw.Grasshopper.Components;

/// <summary>One transactional equipment editor. Columns expose the existing typed static
/// contract; no calculation values, schedules, or coefficients are fabricated.</summary>
internal static class EnvironmentalEquipmentDialog
{
    private sealed record Field(string Path,string Caption,string Kind="number",string[]? Choices=null);
    public static void Edit(ZoneManagerComponent owner)=>EditDraft(owner,owner.StaticEnvironmentalEquipmentText,null,owner.SetStaticEnvironment);
    internal static void EditDraft(ZoneManagerComponent owner,string? text,string? selected,Action<string> commit)
    {
        var old=A.Parse(text);
        var root=JsonNode.Parse(old is null?"{\"Evidence\":\"\",\"Surfaces\":[],\"BulkAir\":[],\"Coils\":[],\"Humidifiers\":[]}":A.Save(old))!.AsObject();
        var surfaces=owner.SurfaceChoices();var zones=owner.EnvironmentZoneChoices();var ahus=selected is null?owner.EnvironmentAhuChoices():new[]{selected};var circuits=owner.ActiveMultiEmitterGraph().Circuits;
        Field Z(string path="ZoneId")=>new(path,"Zone ID","text",zones);
        Field H()=>new("AhuId","AHU ID","text",ahus);
        Field E(string path="Evidence")=>new(path,"Source evidence","text");
        Field B(string path,string label)=>new(path,label,"bool",new[]{"true","false"});
        Field[] Control(string prefix)=>new[]{Z(prefix+"ZoneId"),new Field(prefix+"TargetRelativeHumidity","RH target [0–1]"),new Field(prefix+"Gain","Humidity gain")};
        var defs=new (string Key,string Title,Field[] Fields)[]{
            ("Surfaces","Interior surfaces",new[]{Z(),new Field("SurfaceId","Thermal surface ID","text",surfaces.Select(x=>x.SurfaceId).ToArray()),new Field("AreaM2","Area [m²]"),new Field("VaporTransferKgPerM2HourPa","Vapour transfer [kg/(m²·h·Pa)]"),new Field("VaporizationEnthalpyKwhKg","Vaporization [kWh/kg]"),new Field("InitialFilmKg","Initial liquid [kg]"),E(),new Field("MixedPhase.FreezingIntervalK","Freezing interval [K]"),new Field("MixedPhase.InitialLiquidTemperatureC","Initial liquid [°C]"),E("MixedPhase.Evidence")}),
            ("BulkAir","Bulk-air condensation",new[]{Z(),new Field("MaximumLiquidKg","Maximum retained liquid [kg]"),new Field("VaporizationEnthalpyKwhKg","Vaporization [kWh/kg]"),E()}),
            ("Coils","Heating / cooling coils",new[]{H(),new Field("CircuitId","Hydronic circuit ID","text",circuits.Select(c=>c.Id).ToArray()),new Field("Service","Service","text",new[]{"Heating","Cooling"}),new Field("TargetSupplyCelsius","Supply air target [°C]"),new Field("OutletCelsius","Circuit supply [°C]"),new Field("MaximumKw","Rated thermal output [kW]"),new Field("Priority","Priority","integer"),new Field("MinimumApproachK","Minimum approach [K]"),B("Reheat","Reheat"),new Field("WaterSide.UaWPerK","Water-side UA [W/K]"),new Field("WaterSide.WaterMassFlowKgPerHour","Water flow [kg/h]"),new Field("WaterSide.WaterSpecificHeatKwhPerKgK","Water cp [kWh/(kg·K)]"),new Field("Wet.ApparatusDewPointCelsius","Apparatus dew point [°C]"),new Field("Wet.BypassFraction","Bypass fraction"),new Field("Wet.TargetHumidityRatio","Target humidity [kg/kg]"),B("Wet.FullEnthalpy","Full enthalpy"),B("Wet.AutomaticDryWet","Automatic dry/wet")}.Concat(Control("Wet.ZoneControl.")).ToArray()),
            ("Humidifiers","Humidifiers",new[]{H(),new Field("TargetHumidityRatio","Target humidity [kg/kg]"),new Field("MaximumElectricKw","Maximum electricity [kW]"),B("Evaporative","Evaporative"),B("AfterHeating","After heating"),new Field("AtomizationPump.PressurePa","Atomization pressure [Pa]"),new Field("AtomizationPump.Efficiency","Atomization efficiency [0–1]"),new Field("AtomizationPump.WaterDensityKgM3","Water density [kg/m³]"),new Field("FeedWaterCelsius","Feedwater [°C]"),new Field("MaximumWaterKg","Maximum water [kg/h]"),new Field("VerifiedColdPreheat.MaximumElectricKw","Cold preheat [kW]"),new Field("VerifiedColdPreheat.TargetInletCelsius","Cold preheat target [°C]"),E("VerifiedColdPreheat.Evidence")}.Concat(Control("ZoneControl.")).ToArray())};
        using var form=new Form{Text="Zone Manager — Physical treatment and moisture",Width=1220,Height=660,StartPosition=FormStartPosition.CenterScreen,MinimizeBox=false};
        var header=new TableLayoutPanel{Dock=DockStyle.Top,Height=72,ColumnCount=2,RowCount=2};
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,170));header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        header.Controls.Add(new Label{Text="Equipment provenance",Dock=DockStyle.Fill},0,0);
        var evidence=new TextBox{Text=root["Evidence"]?.GetValue<string>()??"",Dock=DockStyle.Fill,ReadOnly=selected is not null&&old is not null};header.Controls.Add(evidence,1,0);
        var instructions=new Label{Text="Add or delete rows. Leave optional groups blank to disable them. Select existing owner IDs. No hourly data is created; surface IDs must match the prepared thermal geometry.",Dock=DockStyle.Fill};header.Controls.Add(instructions,0,1);header.SetColumnSpan(instructions,2);
        var tabs=new TabControl{Dock=DockStyle.Fill};var grids=new Dictionary<string,DataGridView>();
        foreach(var d in defs.Where(d=>selected is null||d.Key is "Coils" or "Humidifiers"))
        {
            var page=new TabPage(d.Title);var grid=new DataGridView{Dock=DockStyle.Fill,AllowUserToAddRows=true,AllowUserToDeleteRows=true,AutoSizeRowsMode=DataGridViewAutoSizeRowsMode.AllCells,SelectionMode=DataGridViewSelectionMode.RowHeaderSelect};
            foreach(var f in d.Fields)
            {
                DataGridViewColumn col;
                if(f.Choices is not null){var combo=new DataGridViewComboBoxColumn();combo.Items.Add("");foreach(var c in f.Choices.Distinct())combo.Items.Add(c);col=combo;}
                else col=new DataGridViewTextBoxColumn();
                col.Name=f.Path;col.HeaderText=f.Caption;col.Width=f.Kind=="text"?195:150;grid.Columns.Add(col);
            }
            foreach(var obj in root[d.Key]!.AsArray().Where(o=>selected is null||o?["AhuId"]?.GetValue<string>()==selected))
            {
                var index=grid.Rows.Add();for(int i=0;i<d.Fields.Length;i++)
                {
                    var f=d.Fields[i];JsonNode? val=obj;foreach(var part in f.Path.Split('.'))val=val?[part];
                    if(val is null)continue;var cellText=f.Kind=="text"?val.GetValue<string>():val.ToJsonString();
                    if(grid.Columns[i] is DataGridViewComboBoxColumn combo&&!combo.Items.Contains(cellText))combo.Items.Add(cellText);grid.Rows[index].Cells[i].Value=cellText;
                }
            }
            if(d.Key=="Surfaces")
            {
                grid.Columns["AreaM2"].ReadOnly=true;grid.Columns["ZoneId"].ReadOnly=true;
                grid.CurrentCellDirtyStateChanged+=(_,_)=>{if(grid.IsCurrentCellDirty)grid.CommitEdit(DataGridViewDataErrorContexts.Commit);};
                grid.CellValueChanged+=(_,e)=>{if(e.RowIndex<0||e.ColumnIndex!=grid.Columns["SurfaceId"].Index)return;var row=grid.Rows[e.RowIndex];var id=Convert.ToString(row.Cells["SurfaceId"].Value);var c=surfaces.SingleOrDefault(x=>x.SurfaceId==id);row.Cells["ZoneId"].Value=c?.ZoneId;row.Cells["AreaM2"].Value=c?.AreaM2.ToString("R",CultureInfo.InvariantCulture);};
            }
            if(d.Key=="Coils")
            {
                grid.Columns["Service"].ReadOnly=true;grid.Columns["OutletCelsius"].ReadOnly=true;
                grid.CurrentCellDirtyStateChanged+=(_,_)=>{if(grid.IsCurrentCellDirty)grid.CommitEdit(DataGridViewDataErrorContexts.Commit);};
                grid.CellValueChanged+=(_,e)=>{if(e.RowIndex<0||e.ColumnIndex!=grid.Columns["CircuitId"].Index)return;var row=grid.Rows[e.RowIndex];var id=Convert.ToString(row.Cells["CircuitId"].Value);var c=circuits.SingleOrDefault(x=>x.Id==id);row.Cells["Service"].Value=c?.Service;row.Cells["OutletCelsius"].Value=c?.Supply.ToString("R",CultureInfo.InvariantCulture);};
            }
            grids.Add(d.Key,grid);page.Controls.Add(grid);tabs.TabPages.Add(page);
        }
        var bottom=new FlowLayoutPanel{Dock=DockStyle.Bottom,Height=45,FlowDirection=FlowDirection.RightToLeft};
        var cancel=new Button{Text="Cancel",DialogResult=DialogResult.Cancel,Width=100};var apply=new Button{Text="Apply",Width=100};bottom.Controls.Add(cancel);bottom.Controls.Add(apply);
        apply.Click+=(_,_)=>{
            try
            {
                var next=(JsonObject)root.DeepClone();next["Evidence"]=evidence.Text.Trim();
                foreach(var d in defs)
                {
                    if(!grids.TryGetValue(d.Key,out var grid))continue;grid.EndEdit();var list=new JsonArray();
                    foreach(DataGridViewRow row in grid.Rows)
                    {
                        if(row.IsNewRow)continue;var item=new JsonObject();
                        for(int i=0;i<d.Fields.Length;i++)
                        {
                            var f=d.Fields[i];var raw=Convert.ToString(row.Cells[i].Value)?.Trim();if(string.IsNullOrEmpty(raw))continue;
                            JsonNode value=f.Kind switch {"text"=>JsonValue.Create(raw)!,"bool"=>JsonValue.Create(bool.Parse(raw))!,"integer"=>JsonValue.Create(int.Parse(raw,CultureInfo.InvariantCulture))!,_=>JsonValue.Create(double.Parse(raw,CultureInfo.InvariantCulture))!};
                            var path=f.Path.Split('.');var parent=item;foreach(var part in path.Take(path.Length-1)){if(parent[part] is null)parent[part]=new JsonObject();parent=parent[part]!.AsObject();}parent[path[^1]]=value;
                        }
                        if(item.Count>0){if(selected is not null){var entered=item["AhuId"]?.GetValue<string>();if(entered is not null&&entered!=selected)throw new InvalidOperationException("AHU identity is fixed in this editor.");item["AhuId"]=selected;}list.Add(item);}
                    }
                    if(selected is not null){var merged=new JsonArray();var own=new Queue<JsonNode?>(list.Select(x=>x?.DeepClone()));foreach(var other in root[d.Key]!.AsArray()){if(other?["AhuId"]?.GetValue<string>()==selected){if(own.Count>0)merged.Add(own.Dequeue());}else merged.Add(other?.DeepClone());}while(own.Count>0)merged.Add(own.Dequeue());list=merged;}next[d.Key]=list;
                }
                var nextText=next.ToJsonString();var candidate=A.Parse(nextText);
                foreach(var h in candidate?.Humidifiers.Where(h=>selected is null||h.AhuId==selected)??[]){
                    if(h.AfterHeating&&h.FeedWaterCelsius is null)throw new InvalidOperationException("Sequential humidification requires explicit feedwater temperature.");
                    if(h.AtomizationPump is {} pump){if(!h.Evaporative||!h.AfterHeating||h.FeedWaterCelsius is not double feed)throw new InvalidOperationException("Atomization pump requires sequential evaporative humidification and explicit feedwater temperature.");_=pump.NozzleFeedCelsius(feed);}
                }
                commit(nextText);form.DialogResult=DialogResult.OK;form.Close();
            }
            catch(Exception ex) when(ex is InvalidOperationException or ArgumentException or FormatException or OverflowException or System.Text.Json.JsonException){MessageBox.Show(form,ex.Message,"Equipment validation",MessageBoxButtons.OK,MessageBoxIcon.Warning);}
        };
        form.Controls.Add(tabs);form.Controls.Add(header);form.Controls.Add(bottom);form.CancelButton=cancel;form.ShowDialog();
    }
}
#endif
