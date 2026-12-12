namespace PhoneRemote;

public sealed partial class MainForm
{
    private record ScenarioFavoriteChoice(string? Id,string Name);
    private void ShowScenarios()
    {
        using var dialog=new Form{Text="Сценарии для телефона",Size=new(660,860),MinimumSize=new(600,760),StartPosition=FormStartPosition.CenterParent,BackColor=Background,ForeColor=DesktopTheme.Text,Font=Font};
        dialog.HandleCreated+=(_,_)=>{var dark=1;if(DwmSetWindowAttribute(dialog.Handle,20,ref dark,sizeof(int))!=0)DwmSetWindowAttribute(dialog.Handle,19,ref dark,sizeof(int));};
        var body=new FlowLayoutPanel{Dock=DockStyle.Fill,Padding=new(24),FlowDirection=FlowDirection.TopDown,WrapContents=false,AutoScroll=true};dialog.Controls.Add(body);
        body.Controls.Add(Paragraph("Несколько действий одним нажатием на телефоне.\nНапример: открыть фильм, выставить звук и включить режим просмотра.",Muted));
        var list=new ListBox{Height=96,BackColor=Card,ForeColor=DesktopTheme.Text,BorderStyle=BorderStyle.None,DisplayMember="Name",AccessibleName="Сохранённые сценарии",IntegralHeight=false,DrawMode=DrawMode.OwnerDrawFixed,ItemHeight=32};body.Controls.Add(list);
        list.DrawItem+=(_,e)=>{if(e.Index<0)return;using var fill=new SolidBrush(e.State.HasFlag(DrawItemState.Selected)?DesktopTheme.Surface:Card);e.Graphics.FillRectangle(fill,e.Bounds);TextRenderer.DrawText(e.Graphics,((SavedScenario)list.Items[e.Index]).Name,list.Font,Rectangle.Inflate(e.Bounds,-8,0),DesktopTheme.Text,TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis);if(e.State.HasFlag(DrawItemState.Focus))e.DrawFocusRectangle();};
        string? editingId=null;
        var editActions=new FlowLayoutPanel{Height=52,WrapContents=false,Margin=new(0)};
        var newScene=Button("Новый",(_,_)=>{});var remove=Button("Удалить",(_,_)=>{});editActions.Controls.Add(newScene);editActions.Controls.Add(remove);body.Controls.Add(editActions);
        var name=new TextBox{PlaceholderText="Название, например «Кино»",MaxLength=40,BackColor=DesktopTheme.Surface,ForeColor=DesktopTheme.Text,AccessibleName="Название сценария",Margin=new(0,8,0,12)};body.Controls.Add(name);
        body.Controls.Add(Label("Открыть избранное",10,color:Muted));
        var favorite=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,BackColor=DesktopTheme.Surface,ForeColor=DesktopTheme.Text,DisplayMember="Name",FlatStyle=FlatStyle.Flat,AccessibleName="Ярлык сценария",Margin=new(0,0,0,12)};
        favorite.Items.Add(new ScenarioFavoriteChoice(null,"Ничего не запускать"));
        favorite.Items.AddRange(server.ComputerForSettings.Favorites.Items.Select(item=>new ScenarioFavoriteChoice(item.Id,item.Name)).ToArray());favorite.SelectedIndex=0;body.Controls.Add(favorite);
        var volumeRow=new FlowLayoutPanel{Height=52,WrapContents=false,Margin=new(0)};
        var useVolume=new ToggleSwitch{Text="Установить громкость ПК",Width=350,Height=48,ForeColor=DesktopTheme.Text};
        var volume=new NumericUpDown{Minimum=0,Maximum=100,Value=35,Width=76,Enabled=false,BackColor=DesktopTheme.Surface,ForeColor=DesktopTheme.Text,AccessibleName="Громкость сценария, проценты",Margin=new(12,12,0,0)};
        useVolume.CheckedChanged+=(_,_)=>volume.Enabled=useVolume.Checked;volumeRow.Controls.Add(useVolume);volumeRow.Controls.Add(volume);body.Controls.Add(volumeRow);
        body.Controls.Add(Label("Режим просмотра",10,color:Muted));
        var viewing=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,BackColor=DesktopTheme.Surface,ForeColor=DesktopTheme.Text,FlatStyle=FlatStyle.Flat,AccessibleName="Режим просмотра сценария",Margin=new(0,0,0,12)};
        viewing.Items.AddRange(new[]{"Не менять","Включить — не давать ПК засыпать","Выключить"});viewing.SelectedIndex=0;body.Controls.Add(viewing);
        body.Controls.Add(Label("Таймер экрана, минут · 0 — не ставить",10,color:Muted));
        var minutes=new NumericUpDown{Minimum=0,Maximum=240,Value=0,BackColor=DesktopTheme.Surface,ForeColor=DesktopTheme.Text,AccessibleName="Таймер сценария, минуты",Margin=new(0,0,0,12)};body.Controls.Add(minutes);
        var displayOff=new ToggleSwitch{Text="Погасить экран сразу",Height=48,ForeColor=DesktopTheme.Text,Margin=new(0,0,0,12)};body.Controls.Add(displayOff);
        displayOff.CheckedChanged+=(_,_)=>{minutes.Enabled=!displayOff.Checked;viewing.Enabled=!displayOff.Checked;if(displayOff.Checked){minutes.Value=0;viewing.SelectedIndex=0;}};
        var save=Button("Создать сценарий",(_,_)=>{});save.BackColor=DesktopTheme.Text;save.ForeColor=Background;body.Controls.Add(save);
        body.Controls.Add(Paragraph("Таймер сценария заменяет текущий таймер. Экран гаснет без сна ПК.\nПри ошибке сценарий остановится; выполненные шаги не отменяются.",Muted));
        void Reload(string? select=null){list.Items.Clear();list.Items.AddRange(server.ScenariosForSettings.Items);if(list.Items.Count>0)list.SelectedIndex=Math.Max(0,list.Items.Cast<SavedScenario>().ToList().FindIndex(item=>item.Id==select));remove.Enabled=list.SelectedItem is SavedScenario;}
        list.SelectedIndexChanged+=(_,_)=>
        {
            remove.Enabled=list.SelectedItem is SavedScenario;
            if(list.SelectedItem is not SavedScenario selected){editingId=null;save.Text="Создать сценарий";return;}
            editingId=selected.Id;save.Text="Сохранить изменения";name.Text=selected.Name;displayOff.Checked=false;
            var launch=selected.Steps.FirstOrDefault(step=>step.Action=="launch");
            if(launch is not null&&!favorite.Items.Cast<ScenarioFavoriteChoice>().Any(choice=>choice.Id==launch.FavoriteId))favorite.Items.Add(new ScenarioFavoriteChoice(launch.FavoriteId,"Ярлык удалён — выбери другой"));
            favorite.SelectedIndex=Math.Max(0,favorite.Items.Cast<ScenarioFavoriteChoice>().ToList().FindIndex(choice=>choice.Id==launch?.FavoriteId));
            var audio=selected.Steps.FirstOrDefault(step=>step.Action=="volume");useVolume.Checked=audio is not null;volume.Value=audio?.Volume??35;
            minutes.Value=selected.Steps.FirstOrDefault(step=>step.Action=="timer-screen")?.Minutes??0;
            displayOff.Checked=selected.Steps.Any(step=>step.Action=="display-off");
            var mode=selected.Steps.FirstOrDefault(step=>step.Action=="viewing");viewing.SelectedIndex=mode is null?0:mode.Enabled==true?1:2;
        };
        newScene.Click+=(_,_)=>{list.ClearSelected();editingId=null;name.Clear();favorite.SelectedIndex=0;useVolume.Checked=false;volume.Value=35;displayOff.Checked=false;viewing.SelectedIndex=0;minutes.Value=0;save.Text="Создать сценарий";name.Focus();};
        save.Click+=(_,_)=>
        {
            var steps=new List<ScenarioStep>();
            if(favorite.SelectedItem is ScenarioFavoriteChoice{Id:not null} choice)steps.Add(new("launch",FavoriteId:choice.Id));
            if(useVolume.Checked)steps.Add(new("volume",Volume:(int)volume.Value));
            if(viewing.SelectedIndex>0)steps.Add(new("viewing",Enabled:viewing.SelectedIndex==1));
            if(minutes.Value>0)steps.Add(new("timer-screen",Minutes:(int)minutes.Value));
            if(displayOff.Checked)steps.Add(new("display-off"));
            try
            {
                if(steps.Any(step=>step.Action=="launch"&&!server.ComputerForSettings.Favorites.Items.Any(item=>item.Id==step.FavoriteId)))throw new ArgumentException("Выбери существующий ярлык или «Ничего не запускать».");
                var selectedId=editingId;
                if(selectedId is null){server.ScenariosForSettings.Add(name.Text,steps.ToArray());selectedId=server.ScenariosForSettings.Items.Last().Id;}
                else server.ScenariosForSettings.Update(selectedId,name.Text,steps.ToArray());
                Reload(selectedId);
            }
            catch(Exception error)when(error is ArgumentException or InvalidOperationException or IOException or UnauthorizedAccessException){MessageBox.Show(dialog,error.Message,"Не удалось сохранить",MessageBoxButtons.OK,MessageBoxIcon.Information);}
        };
        remove.Click+=(_,_)=>{if(list.SelectedItem is not SavedScenario selected)return;try{server.ScenariosForSettings.Remove(selected.Id);Reload();}catch(Exception error)when(error is IOException or UnauthorizedAccessException){MessageBox.Show(dialog,error.Message,"Не удалось сохранить");}};
        void Fit(){var width=Math.Max(380,body.ClientSize.Width-body.Padding.Horizontal-SystemInformation.VerticalScrollBarWidth-8);foreach(Control control in body.Controls){if(control is System.Windows.Forms.Label label)label.MaximumSize=new(width,0);else control.Width=width;}useVolume.Width=Math.Max(220,width-110);newScene.Width=remove.Width=(width-12)/2;}
        body.SizeChanged+=(_,_)=>Fit();dialog.Shown+=(_,_)=>Fit();Reload();dialog.ShowDialog(this);
    }
}
