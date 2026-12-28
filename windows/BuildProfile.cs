using System;
using System.IO;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

// Only an IPv4 literal and the file digest enter the generated source file.
class BuildProfile {
    static int Main(string[] args) {
        try {
            var data=File.ReadAllBytes("windows.yaml");
            if(data.Length>16384)return 2;
            var text=Encoding.ASCII.GetString(data).Replace("\r\n","\n");
            var list=Regex.Matches(text,"(?m)^    server: \"([0-9.]+)\"$");
            if(list.Count!=1 || !text.Contains("device: EdgeNode") || text.Contains("@IP@"))return 3;
            var address=list[0].Groups[1].Value;
            IPAddress ip;
            if(!IPAddress.TryParse(address,out ip) || ip.GetAddressBytes().Length!=4 || ip.ToString()!=address)return 4;
            string hash;
            using(var sha=SHA256.Create())hash=BitConverter.ToString(sha.ComputeHash(data)).Replace("-","").ToLowerInvariant();
            string source="namespace EdgeNode { internal static class Profile { internal const string Server=\""
                +address+"\"; internal const string Digest=\""+hash+"\"; } }\n";
            File.WriteAllText("Profile.cs",source,Encoding.ASCII);
            return 0;
        }catch{return 1;}
    }
}
