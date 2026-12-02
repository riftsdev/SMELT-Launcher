using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace SmeltLauncher {
    sealed partial class Launcher {
        readonly Font iconFont=new Font("Segoe MDL2 Assets",13);
        string installedId;
        Label details;
        Button options;
        static Label LabelOf(string text,int size,bool bold) {
            return new Label { Text=text,AutoEllipsis=true,Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft,
                ForeColor=bold?Color.White:PaintKit.Soft,Font=new Font("Segoe UI",size,bold?FontStyle.Bold:FontStyle.Regular),Margin=Padding.Empty };
        }
        Button Btn(string text,Action click,bool primary=false) {
            var b=new Button { Text=text,AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,MinimumSize=new Size(0,32),
                FlatStyle=FlatStyle.Flat,BackColor=primary?PaintKit.Accent:PaintKit.Surface,ForeColor=primary?PaintKit.Ink:Color.White,
                Padding=new Padding(8,0,8,0),Margin=new Padding(0,2,6,2),Cursor=Cursors.Hand };
            b.FlatAppearance.BorderSize=0;b.Click+=(s,e)=>click();return b;
        }
        void Nav(FlowLayoutPanel rail,string key,string glyph,string label,Action action) {
            var b=Btn(label,action); b.AutoSize=false;b.Width=156;b.Height=38;b.Margin=new Padding(0,0,0,3);
            b.Padding=new Padding(41,0,0,0);b.TextAlign=ContentAlignment.MiddleLeft;
            b.Paint+=(s,e)=>{PaintKit.Text(e.Graphics,glyph,iconFont,new Rectangle(12,0,23,b.Height),key==view?PaintKit.Accent:PaintKit.Soft);
                if(key==view)using(var brush=new SolidBrush(PaintKit.Accent))e.Graphics.FillRectangle(brush,0,6,3,b.Height-12);};
            navigation[key]=b;rail.Controls.Add(b);
        }
        static TableLayoutPanel Stack(params float[] heights) {
            var t=new TableLayoutPanel { Dock=DockStyle.Fill,ColumnCount=1,RowCount=heights.Length,Margin=Padding.Empty };
            foreach(float h in heights)t.RowStyles.Add(new RowStyle(h<0?SizeType.Percent:SizeType.Absolute,h<0?100:h));return t;
        }
        void BuildUI() {
            BackColor=PaintKit.Ink;
            var shell=new TableLayoutPanel {Dock=DockStyle.Fill,ColumnCount=2,Margin=Padding.Empty};
            shell.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,183));shell.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));Controls.Add(shell);
            var side=Stack(74,-1,40,44);side.BackColor=Color.FromArgb(24,25,28);side.Padding=new Padding(12,0,9,10);shell.Controls.Add(side,0,0);
            var brand=LabelOf("◩  SMELT",21,true);brand.ForeColor=PaintKit.Accent;side.Controls.Add(brand,0,0);
            var rail=new FlowLayoutPanel{Dock=DockStyle.Fill,FlowDirection=FlowDirection.TopDown,WrapContents=false,AutoScroll=true,Margin=Padding.Empty};side.Controls.Add(rail,0,1);
            Nav(rail,"store","\ue719","Loja",()=>Switch("store"));Nav(rail,"library","\ue8f1","Biblioteca",()=>Switch("library"));
            Nav(rail,"favorites","\ue734","Favoritos",()=>Switch("favorites"));Nav(rail,"downloads","\ue896","Downloads",()=>Switch("downloads"));
            Nav(rail,"installed","\ue7fc","Instalados",()=>Switch("installed"));Nav(rail,"community","\ue716","Comunidade",()=>Community());
            Nav(rail,"refresh","\ue72c","Atualizar loja",async()=>await RefreshCatalog());
            economy=new CheckBox{Text="Modo econômico",ForeColor=PaintKit.Soft,Dock=DockStyle.Fill,Checked=File.Exists(Path.Combine(root,"economy"))};
            art.Economy=economy.Checked;side.Controls.Add(economy,0,2);
            var profile=Btn("Minha conta  ↗",()=>ProfileMenu());profile.Dock=DockStyle.Fill;side.Controls.Add(profile,0,3);
            var main=Stack(54,39,152,37,-1,46,45); main.Padding=new Padding(20,6,18,8);shell.Controls.Add(main,1,0);
            var top=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=3,Margin=Padding.Empty};
            top.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));top.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));top.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            account=LabelOf("Perfil local",11,true);top.Controls.Add(account,0,0);connect=Btn("Conectar conta",async()=>await Pair());sync=Btn("Sincronizar",async()=>await Sync(true));
            disconnect=Btn("Desconectar",async()=>await Disconnect());top.Controls.Add(connect,1,0);top.Controls.Add(sync,2,0);main.Controls.Add(top,0,0);
            var bar=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,Margin=Padding.Empty};
            bar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));bar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,47));
            section=LabelOf("Loja",18,true);bar.Controls.Add(section,0,0);
            var field=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,BackColor=PaintKit.Surface,Padding=new Padding(6,2,4,0)};
            field.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,61));field.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
            field.Controls.Add(LabelOf("Buscar",9,false),0,0);search=new TextBox{Dock=DockStyle.Fill,BorderStyle=BorderStyle.None,BackColor=PaintKit.Surface,ForeColor=Color.White,AccessibleName="Buscar jogos"};
            search.TextChanged+=(s,e)=>RenderList();field.Controls.Add(search,1,0);bar.Controls.Add(field,1,0);main.Controls.Add(bar,0,1);
            hero=new Feature(art);hero.Margin=new Padding(0,7,0,2);main.Controls.Add(hero,0,2);
            count=LabelOf("",10,true);main.Controls.Add(count,0,3);grid=new CardGrid(art){BackColor=PaintKit.Ink,Margin=Padding.Empty};grid.Chosen+=SelectCard;main.Controls.Add(grid,0,4);
            actions=new FlowLayoutPanel{Dock=DockStyle.Fill,Margin=Padding.Empty,WrapContents=false,AutoScroll=true};main.Controls.Add(actions,0,5);
            download=Btn("Baixar para Windows",async()=>await Download(),true);install=Btn("Instalar…",async()=>await Install(),true);
            play=Btn("Jogar",()=>LaunchInstalled(),true);web=Btn("Página do jogo ↗",()=>{if(selected!=null)Browser(BaseUrl+"/jogo/"+Uri.EscapeDataString(selected.id));});
            cancel=Btn("Cancelar download",()=>{if(cancellation!=null)cancellation.Cancel();});options=Btn("Opções ▾",()=>GameMenu());
            openFolder=Btn("Abrir pasta",()=>BrowserFolder(RecordDir(local)));remove=Btn("Excluir download",DeleteLocal);uninstall=Btn("Desinstalar…",Uninstall);
            foreach(var b in new[]{play,install,download,web,options,cancel})actions.Controls.Add(b);
            var foot=Stack(4,-1);progress=new ProgressBar{Dock=DockStyle.Fill,Maximum=100,Margin=Padding.Empty};foot.Controls.Add(progress,0,0);
            status=LabelOf("Consultando catálogo oficial…",9,false);foot.Controls.Add(status,0,1);main.Controls.Add(foot,0,6);
            pairCode=LabelOf("",9,false);pairCode.ForeColor=PaintKit.Accent;pairCode.TextChanged+=(s,e)=>{if(pairCode.Text.Length>0)account.Text=pairCode.Text;};
            details=LabelOf("",10,false);
            economy.CheckedChanged+=(s,e)=>{art.Economy=economy.Checked;try{var f=Path.Combine(root,"economy");if(art.Economy)File.WriteAllText(f,"1");else File.Delete(f);}catch(IOException ex){SetStatus(ex.Message);}grid.Invalidate();hero.Invalidate();};
            art.Changed+=()=>{grid.Invalidate();hero.Invalidate();};Switch("store");
            FormClosed+=(s,e)=>{foreach(var b in new[]{openFolder,remove,uninstall,disconnect})b.Dispose();details.Dispose();pairCode.Dispose();iconFont.Dispose();};
        }
        void Menu(Control owner,Action<ContextMenuStrip> fill) {
            var m=new ContextMenuStrip();fill(m);m.Closed+=(s,e)=>m.Dispose();m.Show(owner,new Point(0,owner.Height));
        }
        void ProfileMenu() {
            Menu(navigation["community"],m=>{
                m.Items.Add("Conta SMELT",null,(s,e)=>Browser(BaseUrl+"/conta"));
                if(player!=null)m.Items.Add("Perfil público",null,(s,e)=>Browser(BaseUrl+"/perfil/"+Uri.EscapeDataString(player.username)));
                m.Items.Add("Gerenciar dispositivos",null,(s,e)=>Browser(BaseUrl+"/launcher"));m.Items.Add("Publicar jogo",null,(s,e)=>Browser(BaseUrl+"/publicar"));
                if(token.Length>0)m.Items.Add("Desconectar",null,async(s,e)=>await Disconnect());
            });
        }
        void Community() {
            if(MessageBox.Show("Na sua conta SMELT, abra Amigos para conversar, bloquear ou denunciar jogadores. Em Notificações, consulte convites e mensagens. O perfil controla quem pode ver sua atividade.\n\nAbrir a comunidade no navegador?","Comunidade SMELT",MessageBoxButtons.OKCancel)==DialogResult.OK)
                Browser(BaseUrl+"/conta");
        }
        void GameMenu() {
            Menu(options,m=>{
                if(!String.IsNullOrEmpty(details.Text))m.Items.Add("Detalhes",null,(s,e)=>MessageBox.Show(details.Text,"SMELT"));
                if(local!=null){if(installedId==null&&!installing&&cancellation==null)m.Items.Add("Vincular executável já instalado…",null,(s,e)=>{try{LinkExisting(local);}catch(Exception ex){SetStatus(ex.Message);}});
                    m.Items.Add("Abrir pasta do download",null,(s,e)=>BrowserFolder(RecordDir(local)));
                    if(cancellation==null&&!installing)m.Items.Add("Excluir arquivo baixado…",null,(s,e)=>DeleteLocal());}
                if(installedId!=null&&!installing)m.Items.Add("Desinstalar…",null,(s,e)=>Uninstall());
            });
        }
        void Switch(string next) {
            view=next;section.Text=navigation[next].Text;
            foreach(var p in navigation){p.Value.BackColor=p.Key==view?Color.FromArgb(52,43,38):Color.FromArgb(24,25,28);p.Value.Invalidate();}
            RenderList();
        }
        void RenderList() {
            if(grid==null)return;
            string preferred=selected!=null?selected.id:local!=null?local.id:installedId;
            var cards=new List<Card>();var lookup=catalog.GroupBy(g=>g.id).ToDictionary(g=>g.Key,g=>g.First());
            string q=search.Text.Trim();
            if(view=="downloads") {
                foreach(var r in records){Game g;lookup.TryGetValue(r.id,out g);
                    cards.Add(new Card{Game=g,File=r,Id=r.id,Title=r.title??r.id,Cover=g==null?null:g.cover,Subtitle=VersionStatus(g,r.version,"Baixado")});}
            } else if(view=="installed") {
                foreach(var p in installations){Game g;lookup.TryGetValue(p.Key,out g);
                    cards.Add(new Card{Game=g,Id=p.Key,Title=p.Value.Title??p.Key,Cover=g==null?null:g.cover,Subtitle=VersionStatus(g,p.Value.Version,"Instalado")});}
            } else {
                var source=view=="favorites"?favorites:view=="library"?library:catalog;
                foreach(var g in source.Where(g=>g!=null&&IsId(g.id))) {
                    Game full;lookup.TryGetValue(g.id,out full);var game=full??g;
                    cards.Add(new Card{Game=game,Id=g.id,Title=game.title??g.id,Cover=game.cover,Subtitle=game.Has("windows")?"Windows":game.Has("web")||game.Has("pwa")?"Web":"Outras plataformas"});
                }
            }
            cards=cards.Where(c=>(c.Title+" "+(c.Game==null?"":c.Game.genre)).IndexOf(q,StringComparison.OrdinalIgnoreCase)>=0).ToList();
            count.Text=(view=="store"?"Catálogo":section.Text)+"  ·  "+cards.Count+" "+(cards.Count==1?"jogo":"jogos");
            grid.Bind(cards,preferred);
        }
        internal static string VersionStatus(Game g,string version,string fallback) {
            return g!=null&&!String.IsNullOrWhiteSpace(g.version)&&g.version!=version?"Nova versão · "+g.version:fallback+"  "+version;
        }
        void SelectCard(Card c) {
            selected=c==null?null:c.Game;local=c==null?null:c.File??records.FirstOrDefault(x=>x.id==c.Id);
            installedId=c!=null&&installations.ContainsKey(c.Id)?c.Id:null;
            string summary=c==null?(view=="library"||view=="favorites"?"Conecte a conta e sincronize sua coleção.":"Nenhum jogo para exibir."):
                String.IsNullOrWhiteSpace(selected==null?null:selected.genre)?c.Subtitle:selected.genre+"  /  "+c.Subtitle;
            hero.SelectCard(c,c==null?section.Text.ToUpperInvariant():view=="store"?"EM DESTAQUE":section.Text.ToUpperInvariant(),summary);
            details.Text=selected==null?"":selected.description;
            if(local!=null)details.Text+="\n\n"+local.filename+"  ·  "+SizeText(local.bytes)+"\n"+local.date+"\nSHA-256 "+(String.IsNullOrEmpty(local.officialHash)?"local":"verificado")+"\n"+local.sha256;
            UpdateButtons();
        }
        void UpdateButtons() {
            if(download==null)return;bool free=cancellation==null&&!installing;
            install.Visible=local!=null && installedId==null;install.Enabled=free;
            play.Visible=installedId!=null;play.Enabled=!installing;
            download.Visible=selected!=null&&selected.Has("windows");download.Enabled=free;
            web.Visible=selected!=null;options.Visible=selected!=null||local!=null||installedId!=null;
            cancel.Visible=cancellation!=null;connect.Visible=String.IsNullOrEmpty(token);connect.Enabled=!accountBusy;sync.Visible=!connect.Visible;
        }
    }
}
