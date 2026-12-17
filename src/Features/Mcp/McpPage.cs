using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;

internal sealed class McpHttpClient {
    readonly Uri endpoint;
    readonly JavaScriptSerializer json = new JavaScriptSerializer();
    readonly string token;
    readonly Dictionary<string,Dictionary<string,object>> catalog=new Dictionary<string,Dictionary<string,object>>(StringComparer.Ordinal);
    int nextId;
    string session;
    string version;
    bool ready;

    internal McpHttpClient(string address, string bearer=null) {
        if (!Uri.TryCreate(address, UriKind.Absolute, out endpoint) ||
            (endpoint.Scheme != "https" && !(endpoint.Scheme == "http" && endpoint.IsLoopback)) ||
            !string.IsNullOrEmpty(endpoint.UserInfo))
            throw new ArgumentException("Nhập URL MCP HTTPS hoặc HTTP loopback.");
        token=string.IsNullOrWhiteSpace(bearer)?null:bearer.Trim();
    }

    Dictionary<string,object> Send(string method, object parameters, bool notify=false) {
        int id = ++nextId;
        var body = new Dictionary<string,object> { {"jsonrpc","2.0"}, {"method",method} };
        if(parameters!=null)body.Add("params",parameters);
        if(!notify)body.Add("id",id);
        byte[] payload = Encoding.UTF8.GetBytes(json.Serialize(body));
        var request = (HttpWebRequest)WebRequest.Create(endpoint);
        request.Method = "POST";
        request.AllowAutoRedirect = false;
        request.ContentType = "application/json";
        request.Accept = "application/json, text/event-stream";
        request.Timeout = request.ReadWriteTimeout = 20000;
        if(token!=null)request.Headers[HttpRequestHeader.Authorization]="Bearer "+token;
        if(session!=null)request.Headers["Mcp-Session-Id"]=session;
        if(version!=null)request.Headers["MCP-Protocol-Version"]=version;
        using(var stream=request.GetRequestStream())stream.Write(payload,0,payload.Length);
        using(var response=(HttpWebResponse)request.GetResponse()) {
            if(method=="initialize")session=response.Headers["Mcp-Session-Id"];
            if(notify)return null;
            using(var reader=new StreamReader(response.GetResponseStream(), Encoding.UTF8)) {
                if(response.ContentType.StartsWith("text/event-stream",StringComparison.OrdinalIgnoreCase)) {
                    var data=new StringBuilder();
                    for(int count=0;count<10000 && !reader.EndOfStream;count++) {
                        string line=reader.ReadLine();
                        if(line.StartsWith("data:",StringComparison.Ordinal)) {
                            data.AppendLine(line.Substring(5).TrimStart());
                            if(data.Length>json.MaxJsonLength)throw new IOException("Phản hồi MCP quá dài.");
                        }
                        if(line.Length==0 && data.Length>0) {
                            var item=json.Deserialize<Dictionary<string,object>>(data.ToString());
                            if(item.ContainsKey("id") && Convert.ToString(item["id"])==id.ToString())return ReadResult(item,id);
                            data.Clear();
                        }
                    }
                    throw new IOException("Luồng MCP chưa trả kết quả cho yêu cầu.");
                }
                var raw=new StringBuilder();
                var buffer=new char[4096];
                int size;
                while ((size=reader.Read(buffer,0,buffer.Length))>0) {
                    raw.Append(buffer,0,size);
                    if(raw.Length>json.MaxJsonLength)throw new IOException("Phản hồi MCP quá dài.");
                }
                return ReadResult(json.Deserialize<Dictionary<string,object>>(raw.ToString()),id);
            }
        }
    }

    Dictionary<string,object> ReadResult(Dictionary<string,object> message,int id) {
        if(message==null || !message.ContainsKey("id") || Convert.ToString(message["id"])!=id.ToString())
            throw new IOException("Mã phản hồi MCP không khớp.");
        if(message.ContainsKey("error"))throw new IOException(json.Serialize(message["error"]));
        object result;
        if(!message.TryGetValue("result",out result) || !(result is Dictionary<string,object>))
            throw new IOException("Phản hồi thiếu kết quả MCP.");
        return (Dictionary<string,object>)result;
    }

    internal string[] Connect() {
        ready=false;catalog.Clear();session=version=null;
        var init=Send("initialize",new { protocolVersion="2025-11-25",capabilities=new {},clientInfo=new {name="Rinachi Studio-clone",version="1.0"} });
        version=Convert.ToString(init["protocolVersion"]);
        if(version!="2025-11-25" && version!="2025-06-18" && version!="2025-03-26")
            throw new IOException("Phiên bản MCP chưa hỗ trợ: "+version);
        Send("notifications/initialized",null,true);
        string cursor=null;
        var cursors=new HashSet<string>();
        for(int page=0;page<25;page++) {
            var args=new Dictionary<string,object>();
            if(cursor!=null)args.Add("cursor",cursor);
            var list=Send("tools/list",args);
            foreach(var tool in ((IEnumerable)list["tools"]).Cast<Dictionary<string,object>>()) {
                string name=Convert.ToString(tool["name"]);
                if(!catalog.ContainsKey(name))catalog.Add(name,tool);
            }
            object next;
            if(!list.TryGetValue("nextCursor",out next) || string.IsNullOrEmpty(cursor=Convert.ToString(next))) {
                ready=true;return catalog.Keys.ToArray();
            }
            if(!cursors.Add(cursor))throw new IOException("Máy chủ MCP lặp con trỏ phân trang.");
        }
        throw new IOException("Danh sách công cụ MCP vượt quá 25 trang.");
    }

    internal string Call(string tool,string input) {
        if(!ready)throw new InvalidOperationException("Chưa kết nối máy chủ MCP.");
        if(!catalog.ContainsKey(tool))throw new ArgumentException("Công cụ chưa được máy chủ cung cấp.");
        var arguments=json.Deserialize<Dictionary<string,object>>(input);
        if(arguments==null)throw new ArgumentException("Tham số phải là một đối tượng JSON.");
        return json.Serialize(Send("tools/call",new {name=tool,arguments=arguments}));
    }

    internal string Describe(string tool) {
        Dictionary<string,object> selected;
        if(!catalog.TryGetValue(tool,out selected))return "";
        object description,schema;
        selected.TryGetValue("description",out description);
        selected.TryGetValue("inputSchema",out schema);
        return Convert.ToString(description)+Environment.NewLine+Environment.NewLine+
            (schema==null?"Máy chủ không cung cấp mô tả tham số.":json.Serialize(schema));
    }
}

internal static class McpPage {
    internal static TabPage Create(Action<string> saveAddress) {
        var page=new TabPage("AI MCP");
        var panel=new TableLayoutPanel{Dock=DockStyle.Fill,Padding=new Padding(16),ColumnCount=1,RowCount=6};
        for(int i=0;i<5;i++)panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        panel.RowStyles.Add(new RowStyle(SizeType.Percent,100));
        var row=new FlowLayoutPanel{AutoSize=true,Dock=DockStyle.Fill};
        var url=new TextBox{Width=450,Text=StudioClone.ReadPreference("mcp-url"),AccessibleName="URL máy chủ MCP"};
        var token=new TextBox{Width=220,UseSystemPasswordChar=true,Text=Environment.GetEnvironmentVariable("RINACHI_MCP_TOKEN")??"",AccessibleName="Token MCP tùy chọn"};
        var connect=new Button{Text="Kết nối MCP",AutoSize=true};
        var tools=new ComboBox{Width=260,DropDownStyle=ComboBoxStyle.DropDownList,AccessibleName="Công cụ MCP"};
        var input=new TextBox{Dock=DockStyle.Fill,Multiline=true,Height=70,Text="{}",AccessibleName="Tham số JSON"};
        var call=new Button{Text="Gọi công cụ đã chọn",AutoSize=true,Enabled=false};
        var status=new Label{AutoSize=true,Text="Nhập địa chỉ máy chủ MCP của bạn."};
        var result=new TextBox{Dock=DockStyle.Fill,ReadOnly=true,Multiline=true,ScrollBars=ScrollBars.Vertical};
        var schema=new TextBox{Dock=DockStyle.Fill,ReadOnly=true,Multiline=true,Height=78,ScrollBars=ScrollBars.Vertical,AccessibleName="Mô tả và tham số của công cụ"};
        McpHttpClient client=null;
        EventHandler invalidate=delegate{client=null;tools.Items.Clear();schema.Clear();call.Enabled=false;status.Text="Chưa kết nối MCP.";};
        url.TextChanged+=invalidate;token.TextChanged+=invalidate;
        tools.SelectedIndexChanged+=delegate{string name=tools.SelectedItem as string;schema.Text=client!=null && name!=null?client.Describe(name):"";};
        var reload=new Button{Text="Dùng URL mặc định",AutoSize=true};
        reload.Click+=delegate{url.Text=StudioClone.ReadPreference("mcp-url");};
        var save=new Button{Text="Lưu URL",AutoSize=true};
        save.Click+=delegate{
            try{
                string address=url.Text.Trim();
                if(address.Length>0)new McpHttpClient(address);
                saveAddress(address);
                status.Text="Đã lưu URL máy chủ MCP.";
            }catch(Exception error){status.Text=error.Message;}
        };
        connect.Click+=async delegate {
            connect.Enabled=call.Enabled=url.Enabled=token.Enabled=reload.Enabled=false;
            tools.Items.Clear();client=null;result.Clear();schema.Clear();status.Text="Đang kết nối…";
            try {
                var candidate=new McpHttpClient(url.Text.Trim(),token.Text);
                string[] names=await Task.Run(()=>candidate.Connect());
                client=candidate;tools.Items.AddRange(names);
                if(names.Length>0)tools.SelectedIndex=0;
                status.Text="Đã kết nối MCP · "+names.Length+" công cụ";
            } catch(Exception error){status.Text=error.Message;}
            finally{url.Enabled=token.Enabled=reload.Enabled=connect.Enabled=true;call.Enabled=tools.SelectedIndex>=0;}
        };
        call.Click+=async delegate {
            string name=tools.SelectedItem as string;
            if(client==null || name==null)return;
            string arguments=input.Text;
            if(MessageBox.Show(panel.FindForm(),"Gửi tham số JSON đến công cụ "+name+" trên máy chủ đã kết nối?",
                "Xác nhận gọi MCP",MessageBoxButtons.OKCancel,MessageBoxIcon.Question)!=DialogResult.OK)return;
            call.Enabled=connect.Enabled=url.Enabled=token.Enabled=reload.Enabled=tools.Enabled=false;
            try{result.Text=await Task.Run(()=>client.Call(name,arguments));}
            catch(Exception error){result.Text=error.Message;}
            finally{url.Enabled=token.Enabled=reload.Enabled=tools.Enabled=connect.Enabled=call.Enabled=true;}
        };
        row.Controls.AddRange(new Control[]{url,reload,save,connect});
        panel.Controls.Add(row,0,0);
        var command=new FlowLayoutPanel{Dock=DockStyle.Fill,AutoSize=true,WrapContents=false};
        input.Width=450;command.Controls.Add(input);command.Controls.Add(call);
        var credentials=new FlowLayoutPanel{Dock=DockStyle.Fill,AutoSize=true};
        credentials.Controls.Add(new Label{Text="Token tùy chọn",AutoSize=true});credentials.Controls.Add(token);
        panel.Controls.Add(credentials,0,1);panel.Controls.Add(status,0,2);
        var toolDetails=new TableLayoutPanel{Dock=DockStyle.Fill,AutoSize=true,ColumnCount=1,RowCount=2};
        toolDetails.Controls.Add(tools);toolDetails.Controls.Add(schema);panel.Controls.Add(toolDetails,0,3);
        panel.Controls.Add(command,0,4);panel.Controls.Add(result,0,5);page.Controls.Add(panel);return page;
    }
}


