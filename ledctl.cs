// ledctl - inspect and control KS properties (incl. UVC extension units) of a webcam on Windows
// C# 5 / .NET Framework 4, no dependencies. See README.md.
// Commands:
//   ledctl list [deviceFilter]
//   ledctl get <setGuid> <id> <node|-1> [deviceFilter]
//   ledctl set <setGuid> <id> <node|-1> <hexbytes> [deviceFilter]
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Text;

[ComImport, Guid("29840822-5B84-11D0-BD3B-00A0C911CE86"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface ICreateDevEnum
{
    [PreserveSig] int CreateClassEnumerator([In] ref Guid clsid, out IEnumMoniker ppEnum, int flags);
}

[ComImport, Guid("55272A00-42CB-11CE-8135-00AA004BB851"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IPropertyBag
{
    [PreserveSig] int Read([MarshalAs(UnmanagedType.LPWStr)] string name, [MarshalAs(UnmanagedType.Struct)] out object val, IntPtr errorLog);
    [PreserveSig] int Write([MarshalAs(UnmanagedType.LPWStr)] string name, [In, MarshalAs(UnmanagedType.Struct)] ref object val);
}

[ComImport, Guid("28F54685-06FD-11D2-B27A-00A0C9223196"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IKsControl
{
    [PreserveSig] int KsProperty(IntPtr prop, int propLen, IntPtr data, int dataLen, out int ret);
    [PreserveSig] int KsMethod(IntPtr m, int mLen, IntPtr data, int dataLen, out int ret);
    [PreserveSig] int KsEvent(IntPtr e, int eLen, IntPtr data, int dataLen, out int ret);
}

[ComImport, Guid("720D4AC0-7533-11D0-A5D6-28DB04C10000"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IKsTopologyInfo
{
    [PreserveSig] int get_NumCategories(out int n);
    [PreserveSig] int get_Category(int i, out Guid g);
    [PreserveSig] int get_NumConnections(out int n);
    [PreserveSig] int get_ConnectionInfo(int i, IntPtr conn);
    [PreserveSig] int get_NodeName(int i, IntPtr name, int bufSize, out int nameLen);
    [PreserveSig] int get_NumNodes(out int n);
    [PreserveSig] int get_NodeType(int i, out Guid g);
    [PreserveSig] int CreateNodeInstance(int i, ref Guid iid, out IntPtr obj);
}

static class Prog
{
    [DllImport("ole32.dll")] static extern int CreateBindCtx(int reserved, out IBindCtx ppbc);

    const int GET = 0x1, SET = 0x2, SETSUPPORT = 0x100, BASICSUPPORT = 0x200, TOPOLOGY = 0x10000000;
    static readonly Guid DEV_SPECIFIC = new Guid("941C7AC0-C559-11D0-8A2B-00A0C9255AC1");
    static readonly Guid LP1 = new Guid("CAAE4966-272C-44A9-B792-71953F89DB2B");

    static Dictionary<Guid, string> Known()
    {
        var d = new Dictionary<Guid, string>();
        d[new Guid("941C7AC0-C559-11D0-8A2B-00A0C9255AC1")] = "KSNODETYPE_DEV_SPECIFIC (Extension Unit)";
        d[new Guid("DFF229E1-F70F-11D0-B917-00A0C9223196")] = "KSNODETYPE_VIDEO_STREAMING";
        d[new Guid("DFF229E2-F70F-11D0-B917-00A0C9223196")] = "KSNODETYPE_VIDEO_INPUT_TERMINAL";
        d[new Guid("DFF229E3-F70F-11D0-B917-00A0C9223196")] = "KSNODETYPE_VIDEO_OUTPUT_TERMINAL";
        d[new Guid("DFF229E4-F70F-11D0-B917-00A0C9223196")] = "KSNODETYPE_VIDEO_SELECTOR";
        d[new Guid("DFF229E5-F70F-11D0-B917-00A0C9223196")] = "KSNODETYPE_VIDEO_PROCESSING";
        d[new Guid("DFF229E6-F70F-11D0-B917-00A0C9223196")] = "KSNODETYPE_VIDEO_CAMERA_TERMINAL";
        d[new Guid("DFF229E7-F70F-11D0-B917-00A0C9223196")] = "KSNODETYPE_VIDEO_INPUT_MTT";
        d[new Guid("DFF229E8-F70F-11D0-B917-00A0C9223196")] = "KSNODETYPE_VIDEO_OUTPUT_MTT";
        d[new Guid("C6E13360-30AC-11D0-A18C-00A0C9118956")] = "PROPSETID_VIDCAP_VIDEOPROCAMP";
        d[new Guid("C6E13370-30AC-11D0-A18C-00A0C9118956")] = "PROPSETID_VIDCAP_CAMERACONTROL";
        d[new Guid("C6E13380-30AC-11D0-A18C-00A0C9118956")] = "PROPSETID_VIDCAP_VIDEOCONTROL";
        d[new Guid("1ABDAECA-68B6-4F83-9371-B413907C7B9F")] = "PROPSETID_VIDCAP_SELECTOR";
        d[LP1] = "PROPSETID_LOGITECH_PUBLIC1 (Logitech driver)";
        d[new Guid("1F5D4CA9-DE11-4487-840D-50933C8EC8D1")] = "PROPSETID_VIDCAP_CAMERACONTROL_VIDEO_STABILIZATION?";
        d[new Guid("63610682-5070-49AB-B8CC-B3855E8D221F")] = "Logitech XU USER_HW_CONTROL (LED)";
        d[new Guid("63610682-5070-49AB-B8CC-B3855E8D221D")] = "Logitech XU (221D)";
        d[new Guid("63610682-5070-49AB-B8CC-B3855E8D221E")] = "Logitech XU DEVICE_INFORMATION (221E)";
        d[new Guid("63610682-5070-49AB-B8CC-B3855E8D2250")] = "Logitech XU VIDEO_PIPE_V1 (2250)";
        d[new Guid("63610682-5070-49AB-B8CC-B3855E8D2256")] = "Logitech XU MOTOR_CONTROL (2256)";
        return d;
    }

    static List<Guid> CandidateXU()
    {
        var l = new List<Guid>();
        string[] sfx = { "221A", "221B", "221C", "221D", "221E", "221F", "2250", "2251", "2252", "2253", "2254", "2255", "2256", "2257" };
        foreach (string s in sfx)
        {
            l.Add(new Guid("63610682-5070-49AB-B8CC-B3855E8D" + s));   // Windows GUID byte order
            l.Add(new Guid("82066163-7050-AB49-B8CC-B3855E8D" + s));   // raw descriptor byte order (libwebcam notation)
        }
        string[] other = {
            "49E40215-F434-47FE-B158-0E885023E51B", "FFE52D21-8030-4E2C-82D9-F587D00540BD",
            "69678EE4-410F-40DB-A850-7420D7D8240E", "1F5D4CA9-DE11-4487-840D-50933C8EC8D1",
            "2C49D16A-32B8-4485-3EA8-643A152362F2", "A917C75D-4119-11DA-AE0E-000D56AC7B4C",
            "23E49ED0-1178-4F31-AE52-D2FB8A8D3B48", "0F3F95DC-2632-4C4E-92C9-A04782F43BC8",
            "AB9A0BA2-B14E-4C35-A3A9-5163A4E54B76"
        };
        foreach (string s in other) l.Add(new Guid(s));
        return l;
    }

    static string Hex(byte[] b, int n)
    {
        var sb = new StringBuilder();
        for (int i = 0; i < n && i < b.Length; i++) sb.Append(b[i].ToString("X2"));
        return sb.ToString();
    }

    static byte[] FromHex(string h)
    {
        byte[] r = new byte[h.Length / 2];
        for (int i = 0; i < r.Length; i++) r[i] = Convert.ToByte(h.Substring(i * 2, 2), 16);
        return r;
    }

    // Calls KsProperty. node < 0 => filter level (KSPROPERTY), otherwise KSP_NODE.
    static int Ks(IKsControl ks, Guid set, int id, int flags, int node, byte[] data, int dataLen, out int ret)
    {
        int plen = node >= 0 ? 32 : 24;
        IntPtr p = Marshal.AllocHGlobal(plen);
        IntPtr d = IntPtr.Zero;
        try
        {
            byte[] pb = new byte[plen];
            Array.Copy(set.ToByteArray(), 0, pb, 0, 16);
            Array.Copy(BitConverter.GetBytes(id), 0, pb, 16, 4);
            Array.Copy(BitConverter.GetBytes(node >= 0 ? (flags | TOPOLOGY) : flags), 0, pb, 20, 4);
            if (node >= 0) Array.Copy(BitConverter.GetBytes(node), 0, pb, 24, 4);
            Marshal.Copy(pb, 0, p, plen);
            if (dataLen > 0)
            {
                d = Marshal.AllocHGlobal(dataLen);
                byte[] z = new byte[dataLen];
                if (data != null) Array.Copy(data, z, Math.Min(data.Length, dataLen));
                Marshal.Copy(z, 0, d, dataLen);
            }
            int hr = ks.KsProperty(p, plen, d, dataLen, out ret);
            if (dataLen > 0 && data != null) Marshal.Copy(d, data, 0, Math.Min(data.Length, dataLen));
            return hr;
        }
        finally
        {
            Marshal.FreeHGlobal(p);
            if (d != IntPtr.Zero) Marshal.FreeHGlobal(d);
        }
    }

    // GET with size query. Returns null on failure.
    static byte[] Get(IKsControl ks, Guid set, int id, int node, out int hrOut)
    {
        int ret;
        int hr = Ks(ks, set, id, GET, node, null, 0, out ret);
        int size = ret;
        if (size <= 0 || size > 4096)
        {
            if (hr != 0 && hr != unchecked((int)0x800700EA) && hr != unchecked((int)0x8007007A)) { hrOut = hr; return null; }
            size = 0;
        }
        if (size == 0)
        {
            // fallback: try fixed sizes
            int[] tries = { 1, 2, 4, 8, 12, 16, 32, 64 };
            foreach (int t in tries)
            {
                byte[] b = new byte[t];
                hr = Ks(ks, set, id, GET, node, b, t, out ret);
                if (hr == 0) { hrOut = 0; byte[] r = new byte[ret > 0 && ret <= t ? ret : t]; Array.Copy(b, r, r.Length); return r; }
            }
            hrOut = hr; return null;
        }
        byte[] buf = new byte[size];
        hr = Ks(ks, set, id, GET, node, buf, size, out ret);
        hrOut = hr;
        if (hr != 0) return null;
        if (ret > 0 && ret < size) { byte[] r = new byte[ret]; Array.Copy(buf, r, ret); return r; }
        return buf;
    }

    static List<Guid> SetSupport(IKsControl ks, int node, out int hrOut)
    {
        var res = new List<Guid>();
        int ret;
        int hr = Ks(ks, Guid.Empty, 0, SETSUPPORT, node, null, 0, out ret);
        hrOut = hr;
        if (ret <= 0 || ret > 65536) return res;
        byte[] b = new byte[ret];
        hr = Ks(ks, Guid.Empty, 0, SETSUPPORT, node, b, ret, out ret);
        hrOut = hr;
        if (hr != 0) return res;
        for (int i = 0; i + 16 <= ret; i += 16) { byte[] g = new byte[16]; Array.Copy(b, i, g, 0, 16); res.Add(new Guid(g)); }
        return res;
    }

    static string Name(Dictionary<Guid, string> k, Guid g)
    {
        string s; return k.TryGetValue(g, out s) ? s : "";
    }

    static object OpenFilter(string filter, out string fname)
    {
        fname = null;
        Type t = Type.GetTypeFromCLSID(new Guid("62BE5D10-60EB-11d0-BD3B-00A0C911CE86"));
        ICreateDevEnum de = (ICreateDevEnum)Activator.CreateInstance(t);
        Guid cat = new Guid("860BB310-5D01-11d0-BD3B-00A0C911CE86");
        IEnumMoniker em;
        int hr = de.CreateClassEnumerator(ref cat, out em, 0);
        if (hr != 0 || em == null) { Console.WriteLine("No video devices (hr=0x" + hr.ToString("X8") + ")"); return null; }
        IMoniker[] arr = new IMoniker[1];
        IBindCtx bc; CreateBindCtx(0, out bc);
        while (em.Next(1, arr, IntPtr.Zero) == 0)
        {
            IMoniker m = arr[0];
            object bagObj; Guid bagIid = typeof(IPropertyBag).GUID;
            m.BindToStorage(bc, null, ref bagIid, out bagObj);
            IPropertyBag bag = (IPropertyBag)bagObj;
            object v; string name = "?", path = "?";
            if (bag.Read("FriendlyName", out v, IntPtr.Zero) == 0) name = (string)v;
            if (bag.Read("DevicePath", out v, IntPtr.Zero) == 0) path = (string)v;
            Console.WriteLine("Device: " + name + "  |  " + path);
            if (filter == null || name.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0)
            {
                Guid bf = new Guid("56a86895-0ad4-11ce-b03a-0020af0ba770");
                object f; m.BindToObject(bc, null, ref bf, out f);
                fname = name;
                return f;
            }
        }
        return null;
    }

    [STAThread]
    static int Main(string[] a)
    {
        try
        {
            if (a.Length == 0) { Console.WriteLine("Usage:\n  ledctl list [deviceFilter]\n  ledctl get <setGuid> <id> <node|-1> [deviceFilter]\n  ledctl set <setGuid> <id> <node|-1> <hexbytes> [deviceFilter]\ndeviceFilter: part of the camera name, default = first video device"); return 2; }
            string cmd = a[0].ToLowerInvariant();
            string filt = null;
            if (cmd == "list" && a.Length > 1) filt = a[1];
            if (cmd == "get" && a.Length > 4) filt = a[4];
            if (cmd == "set" && a.Length > 5) filt = a[5];
            string fname;
            object f = OpenFilter(filt, out fname);
            if (f == null) { Console.WriteLine("ERROR: no camera found" + (filt == null ? "" : (" matching '" + filt + "'"))); return 3; }
            Console.WriteLine("Using: " + fname);
            IKsControl ks = f as IKsControl;
            if (ks == null) { Console.WriteLine("ERROR: IKsControl not available"); return 4; }

            if (cmd == "get")
            {
                Guid set = new Guid(a[1]); int id = int.Parse(a[2]); int node = int.Parse(a[3]);
                int hr; byte[] v = Get(ks, set, id, node, out hr);
                Console.WriteLine(v == null ? ("GET FAILED hr=0x" + hr.ToString("X8")) : ("GET OK " + Hex(v, v.Length)));
                return v == null ? 5 : 0;
            }
            if (cmd == "set")
            {
                Guid set = new Guid(a[1]); int id = int.Parse(a[2]); int node = int.Parse(a[3]);
                byte[] val = FromHex(a[4]);
                int hr0; byte[] before = Get(ks, set, id, node, out hr0);
                Console.WriteLine("BEFORE " + (before == null ? ("(unreadable hr=0x" + hr0.ToString("X8") + ")") : Hex(before, before.Length)));
                int ret; int hr = Ks(ks, set, id, SET, node, val, val.Length, out ret);
                Console.WriteLine("SET " + a[4] + " hr=0x" + hr.ToString("X8"));
                int hr2; byte[] after = Get(ks, set, id, node, out hr2);
                Console.WriteLine("AFTER " + (after == null ? ("(unreadable hr=0x" + hr2.ToString("X8") + ")") : Hex(after, after.Length)));
                return hr == 0 ? 0 : 6;
            }

            // ---- list ----
            var known = Known();
            int hrs;
            Console.WriteLine("\n== Property sets at filter level (SETSUPPORT)");
            var fs = SetSupport(ks, -1, out hrs);
            Console.WriteLine("hr=0x" + hrs.ToString("X8") + " count=" + fs.Count);
            foreach (Guid g in fs) Console.WriteLine("  " + g.ToString("B").ToUpperInvariant() + "  " + Name(known, g));

            Console.WriteLine("\n== Logitech LP1 (driver property set), ids 0..31");
            for (int id = 0; id < 32; id++)
            {
                int hr; byte[] v = Get(ks, LP1, id, -1, out hr);
                if (v != null) Console.WriteLine("  LP1 id " + id + " len " + v.Length + " = " + Hex(v, v.Length));
                else if (id < 12) Console.WriteLine("  LP1 id " + id + " hr=0x" + hr.ToString("X8"));
            }

            IKsTopologyInfo topo = f as IKsTopologyInfo;
            if (topo == null) { Console.WriteLine("No IKsTopologyInfo"); return 0; }
            int nn; topo.get_NumNodes(out nn);
            Console.WriteLine("\n== Topology: " + nn + " nodes");
            var xuNodes = new List<int>();
            for (int i = 0; i < nn; i++)
            {
                Guid nt; topo.get_NodeType(i, out nt);
                string nm = "";
                int len; IntPtr buf = Marshal.AllocHGlobal(512);
                if (topo.get_NodeName(i, buf, 512, out len) == 0) nm = Marshal.PtrToStringUni(buf);
                Marshal.FreeHGlobal(buf);
                Console.WriteLine("  Node " + i + ": " + nt.ToString("B").ToUpperInvariant() + " " + Name(known, nt) + "  Name='" + nm + "'");
                if (nt == DEV_SPECIFIC) xuNodes.Add(i);
                var ns = SetSupport(ks, i, out hrs);
                if (ns.Count > 0)
                {
                    Console.WriteLine("    Sets at node (hr=0x" + hrs.ToString("X8") + "):");
                    foreach (Guid g in ns) Console.WriteLine("      " + g.ToString("B").ToUpperInvariant() + "  " + Name(known, g));
                }
            }

            Console.WriteLine("\n== Extension unit probe (candidate GUIDs x XU nodes x selectors 0..32)");
            var cands = CandidateXU();
            foreach (int node in xuNodes)
            {
                // candidates plus sets reported by this node
                var all = new List<Guid>(cands);
                foreach (Guid g in SetSupport(ks, node, out hrs)) if (!all.Contains(g)) all.Add(g);
                foreach (Guid g in all)
                {
                    bool any = false;
                    for (int sel = 0; sel <= 32; sel++)
                    {
                        int hr; byte[] v = Get(ks, g, sel, node, out hr);
                        if (v != null)
                        {
                            if (!any) Console.WriteLine("  Node " + node + " XU " + g.ToString("B").ToUpperInvariant() + " " + Name(known, g));
                            any = true;
                            Console.WriteLine("    Selector " + sel + " len " + v.Length + " = " + Hex(v, v.Length));
                        }
                    }
                }
            }
            Console.WriteLine("\n== DONE");
            Marshal.ReleaseComObject(f);
            return 0;
        }
        catch (Exception ex)
        {
            Console.WriteLine("EXCEPTION: " + ex);
            return 9;
        }
    }
}
