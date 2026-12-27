using System;
using System.IO;
using System.Globalization;
using System.Text;
using Steamworks;
using UnityEngine;

namespace GalaxyCoop.Native {
 public sealed partial class NativeMod {
    // A nickname is presentation only. Never use it in a save path, seat
    // credential, branch, ledger key or authority decision.
    private static readonly string[] lobbyNames=new string[OpeningProtocol.SeatCapacity];
    private static readonly string[] anonymous={"房主","好友甲","好友乙","好友丙"};
    private static string savedName;
    private static string NamePath {get{return Path.Combine(Util.RootFolder(),"GalaxyNickname.txt");}}
    internal static string CleanNickname(string input){
        if(string.IsNullOrEmpty(input))return "";
        var b=new StringBuilder();
        foreach(char c in input){
            if(b.Length>=16)break;
            if(c=='<' || c=='>' || c=='[' || c==']' || char.IsControl(c) || char.IsSurrogate(c) ||
               char.GetUnicodeCategory(c)==UnicodeCategory.Format)continue;
            b.Append(char.IsWhiteSpace(c)?' ':c);
        }
        return b.ToString().Trim();
    }
    internal static string LocalNickname {
        get{
            if(savedName==null){
                try{savedName=File.Exists(NamePath)?CleanNickname(File.ReadAllText(NamePath)):"";}
                catch(IOException){savedName="";}catch(UnauthorizedAccessException){savedName="";}
                if(savedName=="" && SteamManager.Initialized)savedName=CleanNickname(SteamFriends.GetPersonaName());
            }
            return savedName;
        }
    }
    internal static void SetNickname(string value){
        string clean=CleanNickname(value);
        if(clean=="")throw new IOException("请填写有效昵称");
        if(clean!=LocalNickname)File.WriteAllText(NamePath,clean);
        savedName=clean;
        if(four!=null)four.Mark.FourNames[four.Mark.FourSeat]=clean;
        if(FourHost)lobbyNames[0]=clean;
    }
    private static void BeginNames(){
        Array.Clear(lobbyNames,0,lobbyNames.Length);lobbyNames[0]=LocalNickname;
    }
    internal static string Player(int i,int limit=16){
        return SeatLabel(four==null?null:four.Mark,i,limit);
    }
    // The world selector can repaint before the network session starts.
    // Owner, local-seat tag and caption must use one and the same marker.
    private static string SeatName(SubscribedPlanet source,int i){
        if(source!=null && i==source.FourSeat && LocalNickname!="")return LocalNickname;
        var names=source==null?lobbyNames:source.FourNames;
        return names==null || i>=names.Length || string.IsNullOrEmpty(names[i])?(i<anonymous.Length?anonymous[i]:"Guest "+(i+1)):names[i];
    }
    private static string SeatLabel(SubscribedPlanet source,int i,int limit){
        if(i<0 || i>=OpeningProtocol.SeatCapacity)return "待选择";
        int count=source==null?Math.Min(RoomSize,Math.Max(1,Array.FindLastIndex(lobbyNames,x=>!string.IsNullOrEmpty(x))+1)):source.FourHomes.Length;
        string name=SeatName(source,i);
        bool duplicate=false;
        for(int j=0;j<count;j++){
            if(j==i)continue;
            var other=SeatName(source,j);
            if(string.Equals(name,other,StringComparison.OrdinalIgnoreCase) ||
                (name.Length>limit-1 && other.Length>limit-1 && string.Compare(name,0,other,0,limit-1,StringComparison.OrdinalIgnoreCase)==0)){
                duplicate=true;break;
            }
        }
        string tail=duplicate?"·"+(i+1):"";
        int n=Math.Max(1,limit-tail.Length);
        return (name.Length>n?name.Substring(0,n-1)+"…":name)+tail;
    }
    private sealed partial class FourSession {
        private void LoadNames(){
            if(Mark.FourNames==null || Mark.FourNames.Length!=Math.Max(4,Size))Array.Resize(ref Mark.FourNames,Math.Max(4,Size));
            for(int i=0;i<Mark.FourNames.Length;i++)Mark.FourNames[i]=CleanNickname(Mark.FourNames[i]);
            if(LocalNickname!="")Mark.FourNames[me]=LocalNickname;
        }
        private void WriteNickname(BinaryWriter w){w.Write(Mark.FourNames[me]??"");}
        private void ReadNickname(BinaryReader r,int i){
            string raw=r.ReadString();
            if(raw.Length>16)throw new InvalidDataException("昵称过长");
            if(i!=me && raw!=Mark.FourNames[i])Mark.FourNames[i]=CleanNickname(raw);
        }
    }
 }
 public sealed partial class SteamLobby {
    private string nameDraft;
    private void NicknameRow(float y){
        if(nameDraft==null)nameDraft=NativeMod.LocalNickname;
        Text(new Rect(24,y,87,34),"我的昵称",light,15);
        GUI.SetNextControlName("GTnickname");
        nameDraft=GUI.TextField(new Rect(114,y,275,34),nameDraft,16,field);
        EditMode(GUI.GetNameOfFocusedControl()=="GTnumber" || GUI.GetNameOfFocusedControl()=="GTnickname" || GUI.GetNameOfFocusedControl()=="GTfourIP" || GUI.GetNameOfFocusedControl()=="GTfourKey");
        bool changed=nameDraft!=NativeMod.LocalNickname;
        if(KeyButton(new Rect(397,y,125,34),changed?"保存昵称":nameDraft==""?"使用默认":"已使用",changed,changed)){
            NativeMod.SetNickname(nameDraft);nameDraft=NativeMod.LocalNickname;LeaveField();fourError="";
        }
    }
 }
}
