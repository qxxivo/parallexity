using QRCoder;

namespace PhoneRemote;

public sealed partial class MainForm
{
    private void ShowWidgets()
    {
        if (!started || address.SelectedItem is not string host ||
            (!designPreview && host.StartsWith("http://127.")))
        {
            MessageBox.Show(this, "Подключи ПК к домашней сети и выбери его локальный адрес.");
            return;
        }
        using var dialog = new Form { Text = "Виджеты iPhone", ClientSize = new(550,705),
            StartPosition = FormStartPosition.CenterParent, BackColor = Background, ForeColor = DesktopTheme.Text,
            Font = Font, MinimumSize = new(480,500) };
        dialog.HandleCreated += (_,_) => { var dark=1; DwmSetWindowAttribute(dialog.Handle,20,ref dark,sizeof(int)); };
        var body = new FlowLayoutPanel { Dock=DockStyle.Fill, FlowDirection=FlowDirection.TopDown,
            WrapContents=false, AutoScroll=true, Padding=new(24) };
        dialog.Controls.Add(body);
        body.Controls.Add(Label("Виджеты iPhone",19,FontStyle.Bold));
        var intro = Paragraph("Выбери действие и создай личный QR-код. Отсканируй его камерой iPhone для настройки в «Командах».",Muted);
        intro.MaximumSize = new(465,0);
        body.Controls.Add(intro);
        var choices = new ComboBox { Width=405, DropDownStyle=ComboBoxStyle.DropDownList,
            FlatStyle=FlatStyle.Flat, BackColor=Card, ForeColor=DesktopTheme.Text, AccessibleName="Действие виджета" };
        var scenes = server.ScenariosForSettings.Catalog;
        choices.Items.Add("Погасить экран");
        foreach (var scene in scenes) choices.Items.Add("Сценарий · " + scene.Name);
        choices.SelectedIndex=0;
        body.Controls.Add(choices);
        var code = new PictureBox { Size=new(224,224), SizeMode=PictureBoxSizeMode.Zoom, Margin=new(3,8,0,12),Visible=false };
        var note = Paragraph("Ключ работает до отзыва. Не делись кодом. Используй только доверенную домашнюю сеть.",Muted);
        note.MaximumSize=new(460,0);
        var list = new ListBox { Width=405, Height=85, BackColor=Card, ForeColor=DesktopTheme.Text,
            BorderStyle=BorderStyle.None, DisplayMember="Name", AccessibleName="Активные ключи" };
        void ClearCode() { code.Visible=false; code.Image?.Dispose(); code.Image=null; }
        void Reload()
        {
            list.Items.Clear();
            list.Items.AddRange(server.Widgets.Items);
            if(list.Items.Count>0) list.SelectedIndex=list.Items.Count-1;
        }
        choices.SelectedIndexChanged += (_,_) => ClearCode();
        var create = Button("Создать QR-код", (_,_) =>
        {
            try
            {
                var action = choices.SelectedIndex==0 ? "display-off" : scenes[choices.SelectedIndex-1].Id;
                var key = server.Widgets.Create($"{choices.Text} · {DateTime.Now:dd.MM HH:mm:ss}",action);
                ClearCode();
                Reload();
                using var data = QRCodeGenerator.GenerateQrCode(host+"/setup#"+key, QRCodeGenerator.ECCLevel.M);
                using var qrCode = new QRCode(data);
                code.Image=qrCode.GetGraphic(8);
                code.Visible=true;
                body.ScrollControlIntoView(code);
            }
            catch(Exception e) { MessageBox.Show(dialog,e.Message,"Не удалось создать QR-код"); }
        });
        create.Margin=new(3,10,0,4);
        body.Controls.Add(create);
        body.Controls.Add(code);
        body.Controls.Add(note);
        body.Controls.Add(Label("Активные ключи",12,FontStyle.Bold));
        body.Controls.Add(list);
        var revoke = Button("Отозвать ключ", (_,_) =>
        {
            if(list.SelectedItem is not WidgetGrant grant) return;
            if(MessageBox.Show(dialog,grant.Name+"\nВиджет перестанет работать. Продолжить?","Отозвать ключ",MessageBoxButtons.YesNo)!=DialogResult.Yes) return;
            try { server.Widgets.Revoke(grant.Id); ClearCode(); Reload(); }
            catch(Exception e) { MessageBox.Show(dialog,e.Message,"Не удалось отозвать ключ"); }
        });
        revoke.Enabled=false;
        list.SelectedIndexChanged+=(_,_)=>revoke.Enabled=list.SelectedItem is WidgetGrant;
        body.Controls.Add(revoke);
        Reload();
        dialog.FormClosed+=(_,_)=>ClearCode();
        dialog.ShowDialog(this);
    }
}
