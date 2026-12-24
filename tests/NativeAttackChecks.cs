using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;

internal static class NativeAttackChecks
{
    // Read only the executable on disk. No process attachment, hook installation or game calls.
    public static int Verify(string modFile, string gameFile)
    {
        using var exe = File.OpenRead(gameFile);
        const string supported = "05D5145ACE3A6F8CB42DFB2FF0FC83BA4607DD821BC5A701F4DEC124F5642F92";
        if (Convert.ToHexString(SHA256.HashData(exe)) != supported)
            throw new InvalidOperationException("Expected Relink 2.1.1 for this read-only fixture.");
        var header = new byte[65536];
        exe.Position = 0;
        exe.ReadExactly(header);
        var dll = Assembly.LoadFrom(Path.GetFullPath(modFile));
        var type = dll.GetType("ChaosSurvivors.NativeSymbols", throwOnError: true)!;
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        var pin = GCHandle.Alloc(header, GCHandleType.Pinned);
        FileStream? disk = null;
        try
        {
            // Header supplies section mapping only. The resolver must use its file reader for all bytes.
            nint image = pin.AddrOfPinnedObject();
            var symbols = Activator.CreateInstance(type, flags, null, [image, Path.GetFullPath(gameFile)], null)!;
            disk = type.GetField("_diskStream", flags)!.GetValue(symbols) as FileStream
                ?? throw new InvalidOperationException("The fixture must run on disk.");
            var log = new List<string>();
            object[] args = [(Action<string>)log.Add];
            if (!(bool)type.GetMethod("ResolveCore", flags)!.Invoke(symbols, args)!)
                throw new InvalidOperationException(string.Join("; ", log));
            type.GetMethod("ResolveOptional", flags)!.Invoke(symbols, args);
            var failures = 0;
            void Expect(string name, int wanted)
            {
                nint address = (nint)type.GetField(name, flags)!.GetValue(symbols)!;
                long actual = address == 0 ? 0 : address - image;
                Console.WriteLine($"{(actual == wanted ? "PASS" : "FAIL")} {name}: {actual:x} vs {wanted:x}");
                if (actual != wanted) failures++;
            }
            // Independent oracles: loaded-stage manager/update and Em2700 ExHp slot 10, not the
            // array-element cleanup at 97faf0 or another function with a 15-byte matching prefix.
            Expect("PlacementUpdate", 0x97fc10);
            Expect("GatekeeperDummyDamage", 0x35aa4b0);
            Expect("CreateObject", 0x231c00);
            Expect("LoadObject", 0xa58d70);
            Expect("LoadResidentAsset", 0x28fced0);
            Expect("EstExists", 0xc7b080);
            Expect("ResolveEstBank", 0xa85950);
            Expect("SpawnEstVfx", 0x2114020);
            Expect("Ete00cVtable", 0x5abfa10);
            return failures > 0 ? 1 : 0;
        }
        finally
        {
            disk?.Dispose();
            pin.Free();
        }
    }
}
