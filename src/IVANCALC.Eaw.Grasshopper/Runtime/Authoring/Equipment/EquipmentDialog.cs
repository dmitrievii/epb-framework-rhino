#if !GRASSHOPPER_STUBS
using System.Drawing;
using System.Windows.Forms;
namespace IVANCALC.Eaw.Grasshopper.Runtime;

internal static class EquipmentDialog
{
    internal static void Show(string section,IReadOnlyList<PropertyValue> rows,IReadOnlyList<EquipmentInputProjection.Curve> curves,Func<string,bool> canEdit,Action<IReadOnlyDictionary<string,double?>> commit,Func<IReadOnlyList<PropertyValue>> reload,string? initialKey=null,Action? sharedHeatingInstallation=null)
    {
        using var form=new Form{Text="Zone Manager — Building / "+section+" — Physical properties",Width=1080,Height=690,MinimumSize=new Size(780,450),StartPosition=FormStartPosition.CenterParent};
        var tabs=new TabControl{Dock=DockStyle.Fill};var props=new TabPage("Properties");
        var grid=new DataGridView{Dock=DockStyle.Fill,ReadOnly=false,EditMode=DataGridViewEditMode.EditOnKeystrokeOrF2,AllowUserToAddRows=false,AllowUserToDeleteRows=false,AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.Fill,RowHeadersVisible=false};
        foreach(var name in new[]{"Property","Unit","Auto","Override","Effective","Status","Source"})grid.Columns.Add(name,name);
        grid.Columns[1].FillWeight=55;grid.Columns[6].FillWeight=200;for(int i=0;i<grid.Columns.Count;i++)grid.Columns[i].ReadOnly=i!=3;
        grid.Columns[6].Visible=false;
        var pending=new Dictionary<string,double?>(StringComparer.Ordinal);
        var bar=new FlowLayoutPanel{Dock=DockStyle.Bottom,AutoSize=true,WrapContents=true,Padding=new Padding(5)};
        var details=new CheckBox{Text="Show source details",AutoSize=true};details.CheckedChanged+=(_,_)=>grid.Columns[6].Visible=details.Checked;bar.Controls.Add(details);
        var reset=new Button{Text="Reset to Auto",AutoSize=true};var discard=new Button{Text="Discard selected draft",AutoSize=true};
        var apply=new Button{Text="Apply",AutoSize=true};var ok=new Button{Text="OK",AutoSize=true};var cancel=new Button{Text="Cancel",AutoSize=true};
        var status=new Label{AutoSize=true};bool accepted=false;
        string? Selected()=>grid.CurrentRow?.Index is int i&&i>=0&&i<rows.Count?rows[i].Key:null;
        void Update(){var key=Selected();reset.Enabled=key is not null&&canEdit(key);discard.Enabled=key is not null&&pending.ContainsKey(key);apply.Enabled=pending.Count>0;status.Text=pending.Count==0?"No unapplied changes":pending.Count+" unapplied change(s)";}
        void Fill(string? selection=null){grid.Rows.Clear();foreach(var row in rows){var isPending=pending.TryGetValue(row.Key,out var p);var i=grid.Rows.Add(EquipmentUiPresentation.PropertyName(row.Key),row.Unit,row.Auto,isPending?p?.ToString("G",System.Globalization.CultureInfo.CurrentCulture)??"Auto":row.Override,row.Effective,isPending?"Pending":row.Status,row.Source);grid.Rows[i].Cells[3].ReadOnly=!canEdit(row.Key);if(row.Key==selection)grid.CurrentCell=grid.Rows[i].Cells[0];}if(rows.Count==0){var i=grid.Rows.Add("No current qualified owner","—","—","—","—","UNRESOLVED","Resolve Zone Manager; this topology has no qualified reset projection.");grid.Rows[i].ReadOnly=true;}Update();}
        bool ConfirmReset(string key)=>!(key.Contains("Sfp")||key.Contains("Efficiency")&&key.StartsWith("Vent"))||MessageBox.Show(form,"Reset the complete coupled fan or heat-recovery declaration to its template?","Group reset",MessageBoxButtons.OKCancel)==DialogResult.OK;
        void Reset(){var key=Selected();if(key is null||!canEdit(key)||!ConfirmReset(key))return;pending[key]=null;Fill(key);}
        // Edit the Override column directly. Auto and Effective remain read-only; only Apply commits.
        grid.CellValidating+=(_,e)=>{
            if(e.ColumnIndex!=3||e.RowIndex<0||e.RowIndex>=rows.Count)return;var row=rows[e.RowIndex];if(!canEdit(row.Key))return;
            var raw=Convert.ToString(e.FormattedValue,System.Globalization.CultureInfo.CurrentCulture)?.Trim()??"";
            var old=Convert.ToString(grid.Rows[e.RowIndex].Cells[3].Value,System.Globalization.CultureInfo.CurrentCulture)?.Trim()??"";if(raw==old)return;
            double? v=null;
            if(raw.Length==0||raw.Equals("Auto",StringComparison.OrdinalIgnoreCase)){if(!ConfirmReset(row.Key)){e.Cancel=true;return;}}
            else if(double.TryParse(raw,System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.CurrentCulture,out var parsed)&&double.IsFinite(parsed))v=parsed;
            else {MessageBox.Show(form,"Enter a finite number in the displayed unit, or leave empty for Auto.");e.Cancel=true;return;}
            pending[row.Key]=v;grid.Rows[e.RowIndex].Cells[5].Value="Pending";Update();
        };
        bool Apply(){if(!grid.EndEdit())return false;if(pending.Count==0)return true;var selection=Selected();try{commit(new Dictionary<string,double?>(pending,StringComparer.Ordinal));pending.Clear();rows=reload();Fill(selection);return true;}catch(Exception ex){MessageBox.Show(form,ex.Message,"Changes not applied");return false;}}
        bool Leave()=>pending.Count==0||MessageBox.Show(form,"Discard unapplied changes?","Equipment properties",MessageBoxButtons.YesNo,MessageBoxIcon.Warning)==DialogResult.Yes;
        grid.SelectionChanged+=(_,_)=>Update();reset.Click+=(_,_)=>Reset();discard.Click+=(_,_)=>{var key=Selected();if(key is not null){pending.Remove(key);Fill(key);}};
        apply.Click+=(_,_)=>Apply();ok.Click+=(_,_)=>{if(Apply()){accepted=true;form.Close();}};cancel.Click+=(_,_)=>form.Close();form.CancelButton=cancel;
        form.FormClosing+=(_,e)=>{if(!accepted&&!Leave())e.Cancel=true;};
        bar.Controls.AddRange(new Control[]{reset,discard,apply,ok,cancel,status});
        if(sharedHeatingInstallation is not null){var install=new Button{Text="Boiler installation / heating circuits…",AutoSize=true};install.Click+=(_,_)=>{if(pending.Count>0){MessageBox.Show(form,"Apply or discard the current draft first.");return;}try{sharedHeatingInstallation();rows=reload();Fill();}catch(Exception ex){MessageBox.Show(form,ex.Message,"Equipment not changed");}};bar.Controls.Add(install);}
        Fill(initialKey);
        props.Controls.Add(grid);props.Controls.Add(bar);tabs.TabPages.Add(props);Update();
        foreach(var curve in curves)
        {
            var tab=new TabPage(curve.Name);var plot=new Panel{Dock=DockStyle.Fill,BackColor=Color.White};var probe=new Label{Dock=DockStyle.Bottom,Height=40};
            var slider=new TrackBar{Dock=DockStyle.Bottom,Minimum=0,Maximum=curve.Points.Count-1,Value=(curve.Points.Count-1)/2,TickFrequency=2};
            var note=new Label{Dock=DockStyle.Top,Height=52,Text=curve.Source,Padding=new Padding(8)};
            void UpdateProbe(){var v=curve.Points[slider.Value];probe.Text=$"{curve.XLabel}: {v.X:0.###}     {curve.YLabel}: {v.Y:0.###}";plot.Invalidate();}
            plot.Paint+=(_,e)=>{var g=e.Graphics;var r=new RectangleF(78,20,Math.Max(10,plot.ClientSize.Width-105),Math.Max(10,plot.ClientSize.Height-75));var xmin=curve.Points.Min(p=>p.X);var xmax=curve.Points.Max(p=>p.X);var ymin=Math.Min(0,curve.Points.Min(p=>p.Y));var ymax=Math.Max(ymin+1e-9,curve.Points.Max(p=>p.Y));float X(double x)=>r.Left+(float)((x-xmin)/Math.Max(xmax-xmin,1e-9))*r.Width;float Y(double y)=>r.Bottom-(float)((y-ymin)/(ymax-ymin))*r.Height;
                for(int i=0;i<=5;i++){var x=xmin+(xmax-xmin)*i/5;var y=ymin+(ymax-ymin)*i/5;g.DrawLine(Pens.Gainsboro,X(x),r.Top,X(x),r.Bottom);g.DrawLine(Pens.Gainsboro,r.Left,Y(y),r.Right,Y(y));g.DrawString(x.ToString("0.##"),form.Font,Brushes.Black,X(x)-12,r.Bottom+4);g.DrawString(y.ToString("0.##"),form.Font,Brushes.Black,5,Y(y)-7);}
                using var pen=new Pen(Color.SteelBlue,2);g.DrawLines(pen,curve.Points.Select(p=>new PointF(X(p.X),Y(p.Y))).ToArray());var v=curve.Points[slider.Value];g.DrawLine(Pens.DarkGreen,X(v.X),r.Top,X(v.X),r.Bottom);g.FillEllipse(Brushes.DarkGreen,X(v.X)-4,Y(v.Y)-4,8,8);g.DrawString(curve.XLabel,form.Font,Brushes.Black,r.Left+r.Width/2-70,r.Bottom+25);g.DrawString(curve.YLabel,form.Font,Brushes.Black,r.Left,2);};
            slider.ValueChanged+=(_,_)=>UpdateProbe();plot.Resize+=(_,_)=>plot.Invalidate();tab.Controls.Add(plot);tab.Controls.Add(probe);tab.Controls.Add(slider);tab.Controls.Add(note);tabs.TabPages.Add(tab);UpdateProbe();
        }
        var intro=new Label{Dock=DockStyle.Top,Height=55,Padding=new Padding(8),Text=section.StartsWith("Ref / Zul",StringComparison.Ordinal)?"Read-only inspection of the last completed result. Not a current-input or statutory certification claim.":"Edit the Override cells directly. Leave empty for Auto. Apply or OK commits the draft once; Effective values show the last resolved model. Cancel discards unapplied changes."};
        form.Controls.Add(tabs);form.Controls.Add(intro);
        if(!string.IsNullOrEmpty(initialKey)){var i=rows.ToList().FindIndex(r=>r.Key==initialKey);if(i>=0)grid.CurrentCell=grid.Rows[i].Cells[0];}
        form.ShowDialog();
    }
}
#endif
