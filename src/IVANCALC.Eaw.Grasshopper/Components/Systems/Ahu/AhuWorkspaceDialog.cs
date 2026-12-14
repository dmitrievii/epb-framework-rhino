#if !GRASSHOPPER_STUBS
using System.Drawing;
using System.Windows.Forms;
using IVANCALC.Eaw.Grasshopper.Runtime;
namespace IVANCALC.Eaw.Grasshopper.Components;
internal static class AhuWorkspaceDialog
{
    // A topology graph, not an engineering drawing or a simulated flow direction.
    // Each line is a real Stage J edge. Section tiles remain separate when the
    // source contract has no explicit per-section air-node attachment.
    private static Control NetworkCanvas(AhuWorkspace.Edge[] edges,Action edit)
    {
        var names=edges.SelectMany(e=>new[]{e.From,e.To}).Distinct(StringComparer.Ordinal).ToArray();
        var columns=Math.Max(1,Math.Min(5,names.Length));
        var rows=(names.Length+columns-1)/columns;
        var panel=new Panel{Width=columns*155+24,Height=rows*112+24,BackColor=SystemColors.Window,BorderStyle=BorderStyle.FixedSingle};
        var nodes=names.Select((n,i)=>(n,r:new RectangleF(12+(i%columns)*155,16+(i/columns)*112,126,42))).ToDictionary(t=>t.n,t=>t.r,StringComparer.Ordinal);
        var links=new List<(PointF Start,PointF End)>();
        PointF Center(RectangleF r)=>new(r.Left+r.Width/2,r.Top+r.Height/2);
        PointF Boundary(RectangleF r,PointF other)
        {
            var c=Center(r);var dx=other.X-c.X;var dy=other.Y-c.Y;
            if(Math.Abs(dx)+Math.Abs(dy)<.01f)return c;
            var scale=Math.Min(Math.Abs(dx)<.01f?float.PositiveInfinity:r.Width/2/Math.Abs(dx),Math.Abs(dy)<.01f?float.PositiveInfinity:r.Height/2/Math.Abs(dy));
            return new(c.X+dx*scale,c.Y+dy*scale);
        }
        panel.Paint+=(_,e)=>{
            var g=e.Graphics;g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;links.Clear();
            foreach(var edge in edges){var r1=nodes[edge.From];var r2=nodes[edge.To];var a=Boundary(r1,Center(r2));var b=Boundary(r2,Center(r1));links.Add((a,b));
                using var pen=new Pen(edge.Kind.StartsWith("Fan",StringComparison.Ordinal)?Color.DarkOrange:Color.SteelBlue,2);
                using var cap=new System.Drawing.Drawing2D.AdjustableArrowCap(4,5);pen.CustomEndCap=cap;g.DrawLine(pen,a,b);
                var label=new PointF((a.X+b.X)/2,(a.Y+b.Y)/2);var size=g.MeasureString(edge.Id,panel.Font);var box=new RectangleF(label.X-size.Width/2,label.Y-size.Height/2,size.Width,size.Height);
                g.FillRectangle(SystemBrushes.Window,box);g.DrawString(edge.Id,panel.Font,SystemBrushes.WindowText,box.Location);
            }
            foreach(var item in nodes){var r=item.Value;g.FillRectangle(SystemBrushes.Control,r);g.DrawRectangle(SystemPens.ControlDark,r.X,r.Y,r.Width,r.Height);TextRenderer.DrawText(g,item.Key,panel.Font,Rectangle.Round(r),SystemColors.ControlText,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.WordBreak|TextFormatFlags.EndEllipsis);}
        };
        panel.MouseDown+=(_,e)=>{foreach(var line in links){var dx=line.End.X-line.Start.X;var dy=line.End.Y-line.Start.Y;var n=dx*dx+dy*dy;if(n<.01f)continue;var t=Math.Clamp(((e.X-line.Start.X)*dx+(e.Y-line.Start.Y)*dy)/n,0,1);var x=e.X-line.Start.X-t*dx;var y=e.Y-line.Start.Y-t*dy;if(x*x+y*y<64){edit();break;}}};
        return panel;
    }
    internal static void Show(ZoneManagerComponent owner)
    {
        using var form=new Form{Text="Zone Manager — Building / AHU",Width=1080,Height=760,MinimumSize=new Size(780,480),StartPosition=FormStartPosition.CenterParent,ShowInTaskbar=false};
        DataGridView Table(params string[] headers){var g=new DataGridView{Dock=DockStyle.Fill,ReadOnly=true,AllowUserToAddRows=false,AllowUserToDeleteRows=false,AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.Fill,SelectionMode=DataGridViewSelectionMode.FullRowSelect,MultiSelect=false,RowHeadersVisible=false};foreach(var h in headers)g.Columns.Add(h,h);return g;}
        var roster=Table("AHU ID","Served zones","Connection status");var connections=Table("Zone ID","Physical AHU");var sectionLinks=Table("Physical AHU","Section","Source type","Declared source ID");
        var plants=Table("Service","Generator ID","Connected AHUs","Source availability");
        var diagram=new FlowLayoutPanel{Dock=DockStyle.Fill,AutoScroll=true,FlowDirection=FlowDirection.TopDown,WrapContents=false,Padding=new Padding(8)};
        var issues=new TextBox{Dock=DockStyle.Fill,Multiline=true,ReadOnly=true,ScrollBars=ScrollBars.Vertical};
        var pages=new TabControl{Dock=DockStyle.Fill};
        void Page(string name,Control c){var p=new TabPage(name);p.Controls.Add(c);pages.TabPages.Add(p);}
        var split=new SplitContainer{Dock=DockStyle.Fill,Orientation=Orientation.Horizontal,Height=600,SplitterDistance=220};split.Panel1.Controls.Add(roster);split.Panel2.Controls.Add(diagram);Page("AHU inventory & topology",split);Page("Zone connections",connections);Page("Section connections",sectionLinks);Page("Plant groups",plants);Page("Inventory diagnostics",issues);
        var buttons=new FlowLayoutPanel{Dock=DockStyle.Bottom,AutoSize=true,Padding=new Padding(8),WrapContents=true};
        AhuWorkspace.View? view=null;
        var original=owner.ReadAhuInventory();var draft=original;
        string Selected()=>roster.CurrentRow?.Cells[0].Value as string??throw new InvalidOperationException("Select a physical AHU first.");
        void EditProfile(string? id)=>ProfileSourcesDialog.EditDraft(owner,draft.Profiles,id,v=>{_=IVANCALC.Eaw.Grasshopper.Runtime.Generation.ProfileBoundaries.Parse(v);draft=draft with{Profiles=v};},IVANCALC.Eaw.BuildingIntegration.En16798Part51NativeAhuAuthoring.ParseZoneManager(draft.Ahus).Select(x=>x.Plant.AhuId).ToArray());
        void EditEquipment(string id)=>EnvironmentalEquipmentDialog.EditDraft(owner,draft.Environment,id,v=>{_=IVANCALC.Eaw.Grasshopper.Runtime.Generation.StaticEnvironmentalAuthoring.Parse(v);draft=draft with{Environment=v};});
        void Diagram(){diagram.SuspendLayout();while(diagram.Controls.Count>0)diagram.Controls[0].Dispose();try{var id=roster.CurrentRow?.Cells[0].Value as string;var unit=view?.Units.FirstOrDefault(x=>x.Id==id);if(unit is null)return;diagram.Controls.Add(new Label{AutoSize=true,Text=unit.Id+" — "+unit.Status+"\n"+unit.Source});if(unit.Status!="Orphan graph"){
            var sections=new FlowLayoutPanel{AutoSize=true,WrapContents=true,MaximumSize=new Size(880,0),Padding=new Padding(4)};
            foreach(var section in AhuWorkspace.Sections(draft,unit.Id)){var tile=new Button{Width=195,Height=65,Text=section.Kind+"\n"+section.Detail,FlatStyle=FlatStyle.Flat};tile.Click+=(_,_)=>Run(()=>{if(section.Editor=="profile")EditProfile(unit.Id);else if(section.Editor=="equipment")EditEquipment(unit.Id);else PhysicalInventoryDialog.EditAhu(owner,draft.Ahus,v=>draft=draft with{Ahus=v},unit.Id);});sections.Controls.Add(tile);}
            diagram.Controls.Add(new Label{AutoSize=true,Text="Declared physical sections (not an inferred serial airflow order)"});diagram.Controls.Add(sections);
        }
        var sourceEdges=AhuWorkspace.SectionConnections(draft).Where(x=>x.AhuId==unit.Id).Select(x=>new AhuWorkspace.Edge(x.TargetKind,x.TargetKind+": "+x.TargetId,x.AhuId+": "+x.Section,"Source link")).ToArray();
        if(sourceEdges.Length>0){diagram.Controls.Add(new Label{AutoSize=true,Text="Declared source connections (not air-side order)"});diagram.Controls.Add(NetworkCanvas(sourceEdges,()=>pages.SelectedIndex=2));}
        if(unit.Edges.Length==0){diagram.Controls.Add(new Label{AutoSize=true,Text="No declared pressure graph. No air paths inferred."});return;}diagram.Controls.Add(new Label{AutoSize=true,Text="Declared air network — blue: ducts; orange: fans. Click a link to edit this network."});
        diagram.Controls.Add(NetworkCanvas(unit.Edges,()=>Run(()=>PhysicalInventoryDialog.EditNetworks(owner,draft.Networks,draft.Ahus,unit.Id,v=>{_=AhuWorkspace.Read(null,v,null,owner.EnvironmentZoneChoices());draft=draft with{Networks=v};}))));
        foreach(var edge in unit.Edges){var b=new Button{AutoSize=true,MaximumSize=new Size(900,0),Text=edge.From+"  →  "+edge.To+"    |    "+edge.Id+" · "+edge.Kind,FlatStyle=FlatStyle.Flat};b.Click+=(_,_)=>Run(()=>PhysicalInventoryDialog.EditNetworks(owner,draft.Networks,draft.Ahus,unit.Id,v=>{_=AhuWorkspace.Read(null,v,null,owner.EnvironmentZoneChoices());draft=draft with{Networks=v};}));diagram.Controls.Add(b);}}finally{diagram.ResumeLayout();}}
        void Refresh(){var selected=roster.CurrentRow?.Cells[0].Value as string;view=AhuWorkspace.Read(draft.Ahus,draft.Networks,draft.Co2,owner.EnvironmentZoneChoices());roster.Rows.Clear();foreach(var u in view.Units)roster.Rows.Add(u.Id,string.Join(", ",u.Zones),u.Status);connections.Rows.Clear();foreach(var c in view.Connections)connections.Rows.Add(c.ZoneId,c.AhuId??"No native AHU declared");if(selected is not null)foreach(DataGridViewRow r in roster.Rows)if((string)r.Cells[0].Value==selected){roster.CurrentCell=r.Cells[0];break;}plants.Rows.Clear();foreach(var group in AhuWorkspace.PlantGroups(draft,owner.AhuGeneratorChoices(true),owner.AhuGeneratorChoices(false)))plants.Rows.Add(group.Service,group.GeneratorId,string.Join(", ",group.AhuIds),group.Resolved?"Present in plan":"Unresolved");sectionLinks.Rows.Clear();foreach(var link in AhuWorkspace.SectionConnections(draft)){var index=sectionLinks.Rows.Add(link.AhuId,link.Section,link.TargetKind,link.TargetId);sectionLinks.Rows[index].Tag=link;}form.Text="Zone Manager — Building / AHU"+(draft!=original?" *":"");var diagnostics=view.Issues.ToList();var pg=AhuWorkspace.PlantGroups(draft,owner.AhuGeneratorChoices(true),owner.AhuGeneratorChoices(false));
            diagnostics.AddRange(pg.Where(g=>!g.Resolved).Select(g=>"Unresolved "+g.Service+": "+g.GeneratorId));
            if(pg.GroupBy(g=>g.Service).Any(g=>g.Count()>1))diagnostics.Add("Independent generator groups are declared but not admitted by the current paired HOURLY dispatcher.");
            if(pg.GroupBy(g=>g.GeneratorId,StringComparer.Ordinal).Any(g=>g.Select(x=>x.Service).Distinct().Count()>1))diagnostics.Add("Heating and cooling generator IDs collide in the current paired source contract.");
            if(pg.Length>0)diagnostics.Add("MONTHLY: active physical multi-AHU settlement remains held. HOURLY: common-pair source validation and all existing Calculate gates still apply.");
            issues.Text=diagnostics.Count==0?"No static inventory issues. This is not a Calculate admission certificate.":string.Join(Environment.NewLine,diagnostics);Diagram();}
        void Run(Action action){try{owner.RequireLocalAirAuthoring();action();Refresh();}catch(Exception ex){MessageBox.Show(form,ex.Message,"AHU authoring",MessageBoxButtons.OK,MessageBoxIcon.Warning);}}
        void AddButton(string text,Action action){var b=new Button{Text=text,AutoSize=true};b.Click+=(_,_)=>Run(action);buttons.Controls.Add(b);}
        AddButton("Add / edit physical AHUs…",()=>PhysicalInventoryDialog.EditAhu(owner,draft.Ahus,v=>{_=AhuWorkspace.Read(v,null,null,owner.EnvironmentZoneChoices());draft=draft with{Ahus=v};}));AddButton("Air distribution / fans…",()=>PhysicalInventoryDialog.EditNetworks(owner,draft.Networks,draft.Ahus,roster.CurrentRow?.Cells[0].Value as string,v=>{_=AhuWorkspace.Read(null,v,null,owner.EnvironmentZoneChoices());draft=draft with{Networks=v};}));AddButton("Zone air mass…",()=>PhysicalInventoryDialog.EditCo2(owner,draft.Co2,v=>{_=AhuWorkspace.Read(null,null,v,owner.EnvironmentZoneChoices());draft=draft with{Co2=v};}));AddButton("Ventilation / air treatment…",()=>Separate(()=>BuildingServicesDialog.ShowAhu(owner.BuildingAhuDraft(),owner.BuildingAhuPlan(),owner.SaveBuildingAhu)));
        void Separate(Action edit){if(draft!=original)throw new InvalidOperationException("Apply or discard the inventory draft before editing other physical source owners.");edit();original=owner.ReadAhuInventory();draft=original;}
        AddButton("Selected AHU: physical properties…",()=>PhysicalInventoryDialog.EditAhu(owner,draft.Ahus,v=>draft=draft with{Ahus=v},Selected()));
        AddButton("Reassign existing terminals…",()=>{
            var rows=AhuWorkspace.Read(draft.Ahus,draft.Networks,draft.Co2,owner.EnvironmentZoneChoices()).Connections.Where(c=>c.AhuId is not null).ToArray();
            if(rows.Length==0)throw new InvalidOperationException("No served zones to reassign.");
            using var picker=new Form{Text="Reassign existing physical air terminals",Width=850,Height=510,StartPosition=FormStartPosition.CenterParent};
            var grid=new DataGridView{Dock=DockStyle.Fill,AllowUserToAddRows=false,AllowUserToDeleteRows=false,AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.Fill};
            grid.Columns.Add("ahu","AHU owner");grid.Columns.Add("old","Current served zone");grid.Columns[0].ReadOnly=true;grid.Columns[1].ReadOnly=true;
            var choices=new DataGridViewComboBoxColumn{Name="new",HeaderText="New served zone"};foreach(var r in rows)choices.Items.Add(r.ZoneId);grid.Columns.Add(choices);
            foreach(var r in rows)grid.Rows.Add(r.AhuId,r.ZoneId,r.ZoneId);
            var apply=new Button{Text="Stage connections",Dock=DockStyle.Bottom,Height=35};
            apply.Click+=(_,_)=>{try{if(!grid.EndEdit())throw new InvalidOperationException("Finish the active cell first.");var map=grid.Rows.Cast<DataGridViewRow>().ToDictionary(r=>r.Cells[1].Value as string??throw new InvalidOperationException("Missing current zone."),r=>r.Cells[2].Value as string??throw new InvalidOperationException("Choose a target zone."),StringComparer.Ordinal);
                var next=AhuWorkspace.ReassignTerminals(draft,owner.EnvironmentZoneChoices(),map);
                if(next!=draft&&MessageBox.Show(picker,"Confirm physical terminal reassignment. Duct and fan identities and ratings stay unchanged. Existing air passports/calendars are not migrated; explicitly edit them before Apply inventory if required.","Confirm connections",MessageBoxButtons.YesNo,MessageBoxIcon.Warning)!=DialogResult.Yes)return;
                draft=next;picker.DialogResult=DialogResult.OK;picker.Close();}catch(Exception ex){MessageBox.Show(picker,ex.Message,"Connection validation",MessageBoxButtons.OK,MessageBoxIcon.Warning);}};
            picker.Controls.Add(grid);picker.Controls.Add(apply);picker.Controls.Add(new Label{Dock=DockStyle.Top,Height=68,Padding=new Padding(8),Text="Reassign the existing terminal positions to served zones. Each zone must occur exactly once. Existing branch sizes and equipment identities are retained; use the complete source roster editor for dependent passports."});picker.ShowDialog(form);
        });
        AddButton("Edit variable branches / connections…",()=>{
            PhysicalInventoryDialog.EditNetworks(owner,draft.Networks,draft.Ahus,roster.CurrentRow?.Cells[0].Value as string,v=>{
                var next=AhuWorkspace.BindEditedNetworks(draft,v,owner.EnvironmentZoneChoices());
                if(next!=draft&&MessageBox.Show(form,"Stage explicitly edited graphs and synchronize AHU zone membership? Supply and return paths and coefficients must be authored. Existing source profiles, calendars and coils are NOT migrated automatically. Review them before Apply inventory.","Confirm topology",MessageBoxButtons.YesNo,MessageBoxIcon.Warning)!=DialogResult.Yes)throw new InvalidOperationException("Topology edit cancelled; no changes staged.");
                draft=next;
            },editZoneTopology:true);
        });
        AddButton("Rebind common plant…",()=>{
            var heating=owner.AhuGeneratorChoices(true);var cooling=owner.AhuGeneratorChoices(false);
            using var picker=new Form{Text="Common AHU plant",Width=500,Height=245,StartPosition=FormStartPosition.CenterParent};
            var h=new ComboBox{Dock=DockStyle.Top,DropDownStyle=ComboBoxStyle.DropDownList};h.Items.AddRange(heating);
            var c=new ComboBox{Dock=DockStyle.Top,DropDownStyle=ComboBoxStyle.DropDownList};c.Items.AddRange(cooling);
            var groups=AhuWorkspace.PlantGroups(draft,heating,cooling);
            var currentH=groups.Where(g=>g.Service=="Heating generator").ToArray();var currentC=groups.Where(g=>g.Service=="Cooling generator").ToArray();
            if(currentH.Length==1)h.SelectedItem=currentH[0].GeneratorId;if(currentC.Length==1)c.SelectedItem=currentC[0].GeneratorId;
            var apply=new Button{Text="Stage source pair",Dock=DockStyle.Bottom,Height=36};
            apply.Click+=(_,_)=>{try{var next=AhuWorkspace.RebindCommonPlant(draft,owner.EnvironmentZoneChoices(),heating,cooling,h.SelectedItem as string??"",c.SelectedItem as string??"");if(next!=draft&&MessageBox.Show(picker,"Rebind all active AHU sections? Other physical properties are retained. Calculate admission is unchanged.","Confirm source pair",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;draft=next;picker.DialogResult=DialogResult.OK;}catch(Exception ex){MessageBox.Show(picker,ex.Message,"Source validation");}};
            picker.Controls.Add(apply);picker.Controls.Add(c);picker.Controls.Add(new Label{Text="Cooling generator",Dock=DockStyle.Top});picker.Controls.Add(h);picker.Controls.Add(new Label{Text="Heating generator",Dock=DockStyle.Top});picker.ShowDialog(form);
        });
        AddButton("Rebind selected AHU service…",()=>{
            var id=Selected();var heating=owner.AhuGeneratorChoices(true);var cooling=owner.AhuGeneratorChoices(false);
            using var picker=new Form{Text="AHU source connection — "+id,Width=510,Height=245,StartPosition=FormStartPosition.CenterParent};
            var service=new ComboBox{Dock=DockStyle.Top,DropDownStyle=ComboBoxStyle.DropDownList};service.Items.AddRange(new[]{"Heating generator","Cooling generator"});
            var source=new ComboBox{Dock=DockStyle.Top,DropDownStyle=ComboBoxStyle.DropDownList};
            service.SelectedIndexChanged+=(_,_)=>{source.Items.Clear();source.Items.AddRange(service.SelectedIndex==0?heating:cooling);var current=AhuWorkspace.SectionConnections(draft).SingleOrDefault(x=>x.AhuId==id&&x.TargetKind==(string?)service.SelectedItem);if(current is not null)source.SelectedItem=current.TargetId;};service.SelectedIndex=0;
            var apply=new Button{Text="Stage connection",Dock=DockStyle.Bottom,Height=36};
            apply.Click+=(_,_)=>{try{var next=AhuWorkspace.RebindPlantGroup(draft,owner.EnvironmentZoneChoices(),heating,cooling,new[]{id},service.SelectedIndex==0,source.SelectedItem as string??"");draft=next;picker.DialogResult=DialogResult.OK;}catch(Exception ex){MessageBox.Show(picker,ex.Message,"Source validation");}};
            picker.Controls.Add(apply);picker.Controls.Add(new Label{Text="Independent source groups can be authored; calculation still requires qualified settlement.",Dock=DockStyle.Top,Height=48});picker.Controls.Add(source);picker.Controls.Add(new Label{Text="Existing physical generator",Dock=DockStyle.Top});picker.Controls.Add(service);picker.ShowDialog(form);
        });
        AddButton("Apply inventory",()=>{if(draft==original)return;var before=AhuWorkspace.Read(original.Ahus,original.Networks,original.Co2,owner.EnvironmentZoneChoices());var after=AhuWorkspace.Read(draft.Ahus,draft.Networks,draft.Co2,owner.EnvironmentZoneChoices());var retired=before.Units.Where(u=>!after.Units.Any(x=>x.Id==u.Id)).Select(u=>u.Id).ToArray();if(retired.Length>0&&MessageBox.Show(form,"Retire physical AHU identities: "+string.Join(", ",retired)+"?","Confirm retirement",MessageBoxButtons.YesNo,MessageBoxIcon.Warning)!=DialogResult.Yes)return;owner.SaveAhuInventory(original,draft);original=owner.ReadAhuInventory();draft=original;});
        AddButton("Discard draft",()=>{draft=original;});
        AddButton("Selected AHU: coils / humidifiers…",()=>EditEquipment(Selected()));
        AddButton("Selected AHU: air treatment…",()=>EditProfile(Selected()));
        AddButton("Complete source roster…",()=>EditProfile(null));
        var close=new Button{Text="Close",AutoSize=true,DialogResult=DialogResult.Cancel};buttons.Controls.Add(close);form.CancelButton=close;
        sectionLinks.CellDoubleClick+=(_,e)=>{if(e.RowIndex>=0&&sectionLinks.Rows[e.RowIndex].Tag is AhuWorkspace.SectionConnection link)Run(()=>{if(link.Editor=="profile")EditProfile(link.AhuId);else EditEquipment(link.AhuId);});};
        roster.SelectionChanged+=(_,_)=>Diagram();form.Controls.Add(pages);form.Controls.Add(buttons);form.Controls.Add(new Label{Dock=DockStyle.Top,Height=58,Padding=new Padding(8),Text="Physical AHUs and air distribution use canonical physical equipment and air-network ownership. Arrows are declared graph orientation, not measured airflow. Inventory changes are staged until Apply inventory. Selected AHU sections and source roster are staged with topology. Legacy singleton treatment uses a separate transaction. Calculate admission is unchanged."});
        form.FormClosing+=(_,e)=>{if(draft!=original&&MessageBox.Show(form,"Discard unapplied air inventory changes?","Building / AHU",MessageBoxButtons.YesNo,MessageBoxIcon.Warning)!=DialogResult.Yes)e.Cancel=true;};
        Refresh();form.ShowDialog();
    }
}
#endif
