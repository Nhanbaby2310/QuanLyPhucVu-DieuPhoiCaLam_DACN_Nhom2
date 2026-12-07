using DACS_Nhom19.Options;
using DACS_Nhom19.Services.Attendance;
using Microsoft.AspNetCore.Http;

static class AttendancePublicUrlChecks
{
    public static void Run(Action<bool,string> check)
    {
        var request = new DefaultHttpContext().Request;
        request.Scheme = "https"; request.Host = new HostString("localhost",7150);
        var options = new AttendanceOptions { UseLanAddressForLocalRequests = true };
        check(AttendancePublicUrl.Resolve(request,options,()=>"192.168.1.44") == "http://192.168.1.44:5156",
            "QR generated from Visual Studio HTTPS localhost points phones to LAN HTTP");
        options.PublicBaseUrl = "https://nhahang.example.com/";
        check(AttendancePublicUrl.Resolve(request,options,()=>"192.168.1.44") == "https://nhahang.example.com",
            "configured public HTTPS domain takes precedence over LAN discovery");
        options.PublicBaseUrl = "https://localhost:7150";
        check(AttendancePublicUrl.Resolve(request,options,()=>"192.168.1.44") == "http://192.168.1.44:5156",
            "old localhost public URL is corrected during local development");
        options.PublicBaseUrl = "";
        request.Scheme = "http"; request.Host = new HostString("192.168.1.44",5156);
        check(AttendancePublicUrl.Resolve(request,options,()=>throw new Exception("Unexpected discovery")) == "http://192.168.1.44:5156",
            "phone request preserves the reachable LAN origin");
        request.Scheme = "https"; request.Host = new HostString("localhost",7150);
        options.UseLanAddressForLocalRequests = false;
        check(AttendancePublicUrl.Resolve(request,options,()=>throw new Exception("Unexpected discovery")) == "https://localhost:7150",
            "LAN address discovery is disabled outside the development configuration");
        options.UseLanAddressForLocalRequests = true;
        check(AttendancePublicUrl.Resolve(request,options,()=>"172.20.10.2") == "http://172.20.10.2:5156",
            "changing Wi-Fi or hotspot updates the QR hostname without a code edit");
    }
}
