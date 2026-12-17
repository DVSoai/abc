using System.Linq;

internal static class FlowPorts {
    internal const string Video="Video", Caption="Phụ đề", Audio="Âm thanh", Project="Dự án",
        Words="Văn bản", Condition="Điều kiện", Any="Tất cả", Input="Đầu vào";
    internal static readonly string[] Data={Video,Project,Audio,Caption,Words};

    internal static int Bit(string port) {
        switch(port) {
            case Video:return 1;
            case Audio:return 2;
            case Caption:return 4;
            case Words:return 8;
            case Project:return 16;
            default:return 0;
        }
    }

    internal static bool Matches(string from,string to) {
        return Bit(from)!=0?from==to:
            (from==Any||from==Condition)&&(to==Input||to==Condition);
    }

    internal static string LegacyPort(FlowNode source,FlowNode target) {
        var outputs=Ports(source.Kind,true);
        var inputs=Ports(target.Kind,false);
        return outputs.FirstOrDefault(port=>Bit(port)!=0&&inputs.Contains(port));
    }

    internal static string[] Ports(string kind,bool output) {
            switch(kind) {
                case "note":return new string[0];
                case "start":case "schedule":return output?new[]{Any}:new string[0];
                case "done":return output?new string[0]:new[]{Input,Video,Caption,Audio,Project,Words};
                case "video":case "library":case "folder":case "episodes":case "download-urls":case "download-episodes":
                    return output?new[]{Video}:new[]{Input};
                case "project":case "current-project":return output?new[]{Project}:new[]{Input};
                case "srt":return output?new[]{Caption,Words}:new[]{Input};
                case "audio":return output?new[]{Audio}:new[]{Input};
                case "text":return output?new[]{Words}:new[]{Input};
                case "convert":return output?new[]{Video}:new[]{Video,Caption,Audio,Condition};
                case "review-ai":return output?new[]{Video,Caption,Audio,Project,Words}:new[]{Video,Caption,Condition};
                case "translate-local":case "translate":
                    return output?new[]{Caption,Words}:new[]{Caption,Words,Condition};
                case "translate-srt":return output?new[]{Caption}:new[]{Caption,Condition};
                case "stt":return output?new[]{Caption}:new[]{Video,Audio,Condition};
                case "tts":return output?new[]{Audio}:new[]{Words,Caption,Condition};
                case "dub":return output?new[]{Video,Audio,Caption}:new[]{Video,Caption,Condition};
                case "edit":return output?new[]{Project}:new[]{Video,Caption,Audio,Condition};
                case "open-edit":return output?new[]{Project}:new[]{Video,Caption,Audio,Project,Condition};
                case "render":return output?new[]{Video}:new[]{Project,Condition};
                case "youtube":case "tiktok":case "facebook":case "publish-api":
                    return output?new[]{Any,Video}:new[]{Video,Condition};
                case "condition":return output?new[]{Condition,Any}:new[]{Input};
                default:return output?new[]{Any}:new[]{Input,Video,Caption,Audio,Project,Words};
            }
        }
}
