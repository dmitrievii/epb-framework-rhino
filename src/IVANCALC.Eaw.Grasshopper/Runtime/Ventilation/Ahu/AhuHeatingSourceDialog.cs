#if !GRASSHOPPER_STUBS
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using S=IVANCALC.Eaw.Grasshopper.Runtime.AhuHeatingSources;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>Supplementary fields in the existing Building / Generation property editor.
/// Generator identity/nameplate, emitter, water temperatures and insulation are read-only inherited sources.</summary>
internal static class AhuHeatingSourceDialog
{
    internal static void Show(EawBuildingSystems systems,string systemId,S.Installation? old,Action<S.Installation?> save)
    {
        var owner=systems.Heating.Count==1?systems.Heating[0].Data:null;
        var generator=owner?.ResolvedGenerationPlant?.Generators.Count==1?owner.ResolvedGenerationPlant.Generators[0]:null;
        using var form=new Form{Text="Building / Generation — shared heating installation",Width=1080,Height=700,MinimumSize=new Size(850,570),StartPosition=FormStartPosition.CenterParent};
        var top=new Label{Dock=DockStyle.Top,Height=65,Padding=new Padding(8),Text=$"Existing generator: {generator?.Id??"unresolved"} | {generator?.RatedThermalPowerKilowatts?.ToString("0.###",CultureInfo.CurrentCulture)??"unresolved"} kW.\r\nStandard gas boiler without DHW/storage; no additional generator or energy input. Monthly settlement HOLD. Optional explicit fixed steady hourly branch boundary."};
        var tabs=new TabControl{Dock=DockStyle.Fill};var genTab=new TabPage("Boiler and availability");var circuitTab=new TabPage("Independent heating circuits");
        var fields=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=9,Padding=new Padding(12),AutoScroll=true};fields.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,42));fields.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,58));
        void Row(int index,string name,Control c){fields.RowStyles.Add(new RowStyle(SizeType.Absolute,42));fields.Controls.Add(new Label{Text=name,AutoSize=true,Anchor=AnchorStyles.Left},0,index);c.Dock=DockStyle.Fill;fields.Controls.Add(c,1,index);}
        ComboBox Pick(string[] options,string? current){var c=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList};c.Items.AddRange(options);if(current is not null)c.SelectedItem=current;return c;}
        var year=new TextBox{Text=old?.ConstructionYear.ToString(CultureInfo.InvariantCulture)??""};
        var placement=Pick(Enum.GetNames<H5056BoilerPlacement>(),old?.Boiler.Placement.ToString());
        var modulation=Pick(new[]{"Yes","No"},old is null?null:old.Boiler.Modulating?"Yes":"No");
        var fan=Pick(new[]{H5056AuxiliaryBurnerFanType.None.ToString(),H5056AuxiliaryBurnerFanType.GasOrOil.ToString()},old?.Boiler.BurnerFanType.ToString());
        var age=Pick(Enum.GetNames<H5056AuxiliaryComponentAge>(),old?.Boiler.BurnerFanAge?.ToString());
        void UpdateFan(){age.Enabled=Equals(fan.SelectedItem,H5056AuxiliaryBurnerFanType.GasOrOil.ToString());if(!age.Enabled)age.SelectedIndex=-1;}
        fan.SelectedIndexChanged+=(_,_)=>UpdateFan();UpdateFan();
        var evidence=new TextBox{Text=old?.Boiler.SourceId??""};var yearRound=new CheckBox{Text="Confirmed: available 24 h/day, all year",Checked=old?.YearRoundAvailable==true};var calendarEvidence=new TextBox{Text=old?.CalendarEvidence??""};
        Row(0,"Construction year",year);Row(1,"Boiler location",placement);Row(2,"Modulating burner",modulation);Row(3,"Burner fan",fan);Row(4,"Burner fan age class",age);Row(5,"Boiler source reference",evidence);Row(6,"Availability policy",yearRound);Row(7,"Calendar source reference",calendarEvidence);var fixedControl=new CheckBox{Text="Confirmed: fixed circuit temperature; used hourly when all branch physics are declared",Checked=old?.SupplyControlSource=="FIXED"};Row(8,"Normative control classification",fixedControl);genTab.Controls.Add(fields);
        var independent=new CheckBox{Dock=DockStyle.Top,Height=48,Text="Confirmed: independent conditioned branches only; no common main or riser, no shared pump.",Checked=old?.IndependentConditionedBranchesOnly==true};
        var grid=new DataGridView{Dock=DockStyle.Fill,AllowUserToAddRows=false,AllowUserToDeleteRows=false,AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.Fill,RowHeadersVisible=false};
        foreach(var name in new[]{"Zone","Circuit ID","Pump ID","Branch length [m]","Pump rating [W]"})grid.Columns.Add(name,name);grid.Columns[0].ReadOnly=true;
        grid.Columns.Add(new DataGridViewCheckBoxColumn{Name="Period",HeaderText="Runs throughout heating period"});grid.Columns.Add("Evidence","Circuit source reference");
        grid.Columns.Add("UA","Hourly linear UA [W/(m·K)]");grid.Columns.Add("Dissipation","Pump heat to zone [0–1]");grid.Columns.Add("PhysicsEvidence","Fixed hot branch / heat boundary source (optional)");
        foreach(var z in owner?.ZoneIds.OrderBy(x=>x.Value,StringComparer.Ordinal)??Enumerable.Empty<IVANCALC.Eaw.Core.Primitives.ZoneId>())
        {
            var b=old?.Branches.SingleOrDefault(x=>x.ZoneId==z.Value);var len=owner!.CoreDefinitions.SingleOrDefault(d=>d.ZoneId==z)?.HeatingDistributionAuthoring?.BranchLengthMetres;
            int i=grid.Rows.Add(z.Value,b?.CircuitId??"",b?.PumpId??"",(len??b?.BranchLengthMetres)?.ToString("R",CultureInfo.CurrentCulture)??"",b?.PumpRatedWatts.ToString("R",CultureInfo.CurrentCulture)??"",b?.RunsThroughoutHeatingPeriod==true,b?.Evidence??"",b?.HourlyPhysics?.LinearUaWPerMK.ToString("R",CultureInfo.CurrentCulture)??"",b?.HourlyPhysics?.PumpDissipationToZoneFraction.ToString("R",CultureInfo.CurrentCulture)??"",b?.HourlyPhysics?.Evidence??"");
            if(len.HasValue)grid.Rows[i].Cells[3].ReadOnly=true;
        }
        circuitTab.Controls.Add(grid);circuitTab.Controls.Add(independent);tabs.TabPages.Add(genTab);tabs.TabPages.Add(circuitTab);
        var bar=new FlowLayoutPanel{Dock=DockStyle.Bottom,Height=45,FlowDirection=FlowDirection.RightToLeft};var ok=new Button{Text="Validate & save",Width=130,Enabled=generator is not null};var cancel=new Button{Text="Cancel",DialogResult=DialogResult.Cancel};var clear=new Button{Text="Clear installation",Width=130,Enabled=old is not null};
        static string Cell(DataGridViewRow row,int i)=>Convert.ToString(row.Cells[i].Value,CultureInfo.CurrentCulture)?.Trim()??"";
        static double Num(string v)=>double.TryParse(v,NumberStyles.Float,CultureInfo.CurrentCulture,out var d)&&double.IsFinite(d)?d:throw new ArgumentException("Enter a finite numeric value in every branch length / pump rating field.");
        ok.Click+=(_,_)=>{try{
            if(generator is null||!int.TryParse(year.Text,out var y)||placement.SelectedItem is not string pl||modulation.SelectedItem is not string mod||fan.SelectedItem is not string f)throw new ArgumentException("Complete the boiler installation fields.");
            H5056AuxiliaryComponentAge? a=age.SelectedItem is string ag?Enum.Parse<H5056AuxiliaryComponentAge>(ag):null;
            grid.EndEdit();var rows=grid.Rows.Cast<DataGridViewRow>().Select(r=>new S.Branch(Cell(r,0),Cell(r,1),Cell(r,2),Num(Cell(r,3)),Num(Cell(r,4)),r.Cells[5].Value is true,Cell(r,6)) {HourlyPhysics=Cell(r,7)==""&&Cell(r,8)==""&&Cell(r,9)==""?null:new AhuHeatingCircuitBinding.Physics(Num(Cell(r,7)),Num(Cell(r,8)),Cell(r,9))}).ToArray();
            save(new(systemId,generator.Id,y,new(Enum.Parse<H5056BoilerPlacement>(pl),mod=="Yes",Enum.Parse<H5056AuxiliaryBurnerFanType>(f),a,evidence.Text.Trim()),independent.Checked,yearRound.Checked,calendarEvidence.Text.Trim(),rows){SupplyControlSource=fixedControl.Checked?"FIXED":"SOURCE_DEFINED"});form.DialogResult=DialogResult.OK;
        }catch(Exception ex){MessageBox.Show(form,ex.Message,"Installation not changed",MessageBoxButtons.OK,MessageBoxIcon.Warning);}};
        clear.Click+=(_,_)=>{try{save(null);form.DialogResult=DialogResult.OK;}catch(Exception ex){MessageBox.Show(form,ex.Message,"Installation not changed");}};
        bar.Controls.AddRange(new Control[]{ok,cancel,clear});form.Controls.Add(tabs);form.Controls.Add(top);form.Controls.Add(bar);form.CancelButton=cancel;form.ShowDialog();
    }
}
#endif
