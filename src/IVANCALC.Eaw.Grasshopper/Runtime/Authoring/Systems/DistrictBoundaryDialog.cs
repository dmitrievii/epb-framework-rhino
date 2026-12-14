#if !GRASSHOPPER_STUBS
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Orchestration;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
namespace IVANCALC.Eaw.Grasshopper.Runtime;
internal static class DistrictBoundaryDialog
{
    internal static void Show(EawZoneAssignmentPlan plan,Func<H5050OrdinaryDistrictProduction.Evidence?> read,Action<H5050OrdinaryDistrictProduction.Evidence?> save)
    {
        H5050OrdinaryDistrictProduction.Evidence? old=null;
        try{old=read();}catch(Exception){/* permit explicit repair or clearing */}
        using var form=new Form{Text="Distribution — Common district pipe heat destinations",Width=950,Height=620,MinimumSize=new Size(650,420),StartPosition=FormStartPosition.CenterParent,ShowInTaskbar=false};
        var top=new FlowLayoutPanel{Dock=DockStyle.Top,AutoSize=true,WrapContents=true,Padding=new Padding(8)};
        var rating=new TextBox{Width=90,Text=old?.Physical?.HeatingExchangerRatingKw.ToString("R",CultureInfo.InvariantCulture)??""};
        var source=new TextBox{Width=300,Text=old?.Physical?.SourceId??""};
        var carrier=new ComboBox{Width=210,DropDownStyle=ComboBoxStyle.DropDownList};carrier.Items.Add("District heat — non-renewable");carrier.SelectedIndex=old is null?-1:0;
        top.Controls.AddRange(new Control[]{new Label{Text="Heating exchanger [kW]",AutoSize=true},rating,new Label{Text="Evidence / source",AutoSize=true},source,new Label{Text="Carrier",AutoSize=true},carrier});
        var note=new Label{Dock=DockStyle.Top,Height=72,Padding=new Padding(8),Text="Enter physical heat-loss destination fractions (0–1) for the common conditioned pipe sections. Each column must sum to 1. No automatic area or cost allocation is assumed. Currently only the storage-free, noncirculating residential heating/DHW topology is admitted; All six comparative states are supported with complete evidence; statutory admission is not established."};
        var grid=new DataGridView{Dock=DockStyle.Fill,AllowUserToAddRows=false,AllowUserToDeleteRows=false,RowHeadersVisible=false,AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.Fill};
        grid.Columns.Add("zone","Zone");grid.Columns[0].ReadOnly=true;grid.Columns.Add("dhw","DHW common");grid.Columns.Add("main","Heating main");grid.Columns.Add("riser","Heating riser");
        foreach(var z in plan.Rows){var x=old?.Physical?.Destinations?.FirstOrDefault(d=>d is not null&&d.ZoneId.Value==z.ZoneId);grid.Rows.Add(z.ZoneName,x?.DhwFraction.ToString("R",CultureInfo.InvariantCulture)??"",x?.HeatingMainFraction.ToString("R",CultureInfo.InvariantCulture)??"",x?.HeatingRiserFraction.ToString("R",CultureInfo.InvariantCulture)??"");grid.Rows[grid.Rows.Count-1].Tag=z.ZoneId;}
        var bar=new FlowLayoutPanel{Dock=DockStyle.Bottom,AutoSize=true,Padding=new Padding(8)};
        var ok=new Button{Text="OK",AutoSize=true};var clear=new Button{Text="Clear declaration",AutoSize=true};var cancel=new Button{Text="Cancel",AutoSize=true,DialogResult=DialogResult.Cancel};bar.Controls.AddRange(new Control[]{ok,clear,cancel});form.CancelButton=cancel;
        void Error(Exception ex)=>MessageBox.Show(form,ex.Message,"Common pipe destinations",MessageBoxButtons.OK,MessageBoxIcon.Warning);
        double N(object? value){var t=Convert.ToString(value,CultureInfo.InvariantCulture);if(!double.TryParse(t,NumberStyles.Float,CultureInfo.InvariantCulture,out double x)&&!double.TryParse(t,NumberStyles.Float,CultureInfo.CurrentCulture,out x))throw new InvalidOperationException("Enter a numerical value in every required cell.");return x;}
        ok.Click+=(_,_)=>{try{if(!grid.EndEdit())return;if(carrier.SelectedIndex!=0)throw new InvalidOperationException("Select the confirmed district carrier.");var id=DistrictBoundaryAuthoring.Owner(plan)??throw new InvalidOperationException("The current generator is not the supported default district owner.");var d=grid.Rows.Cast<DataGridViewRow>().Select(r=>new H5056OrdinarySharedDistrictSettlement.HeatDestination(new ZoneId((string)r.Tag!),N(r.Cells[1].Value),N(r.Cells[2].Value),N(r.Cells[3].Value))).ToArray();save(new(new(id,source.Text,d,N(rating.Text)),H5050EnergyCarrier.DistrictHeatNonRenewable));form.DialogResult=DialogResult.OK;}catch(Exception ex){Error(ex);}};
        clear.Click+=(_,_)=>{try{if(MessageBox.Show(form,"Clear the saved physical evidence?","Distribution",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;save(null);form.DialogResult=DialogResult.OK;}catch(Exception ex){Error(ex);}};
        form.Controls.Add(grid);form.Controls.Add(note);form.Controls.Add(top);form.Controls.Add(bar);form.ShowDialog();
    }
}
#endif
