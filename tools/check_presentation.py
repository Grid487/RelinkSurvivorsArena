"""Read-only PE/asset checks for the Survivors presentation bindings (Relink 2.1.1)."""
from pathlib import Path
import re
import struct
import subprocess
from msgpack_lite import loads, Map
from mastery_effects import build_variant
from vfxnames.est import parse_bytes, read_i16, read_u16, read_u32, sub_effects

PROJECT = Path(__file__).resolve().parents[1]
GAME = PROJECT.parents[2]
EXE = GAME / "granblue_fantasy_relink.exe"
TOOL = GAME / "mods/GBFRDataTools.exe/net9.0/GBFRDataTools.exe"
CACHE = PROJECT / ".cache/extract"

def asset(rel):
    path = CACHE / rel
    data_i = GAME / "data.i"
    if path.is_file() and data_i.is_file() and path.stat().st_mtime < data_i.stat().st_mtime:
        path.unlink()   # stale extraction from an older game build
    if not path.is_file():
        subprocess.run([str(TOOL), "extract", "-i", str(GAME/"data.i"), "-o", str(CACHE), "-f", rel], check=True, capture_output=True)
    return path.read_bytes()

def check_pe():
    with EXE.open("rb") as f:
        f.seek(0x3c)
        pe = struct.unpack("<I", f.read(4))[0]
        f.seek(pe)
        assert f.read(4) == b"PE\0\0"
        header = f.read(20)
        nsec = struct.unpack_from("<H", header, 2)[0]
        opt = struct.unpack_from("<H", header, 16)[0]
        f.seek(pe+24+opt)
        secs = []
        for _ in range(nsec):
            h = f.read(40)
            vsize, rva, rawsize, raw = struct.unpack_from("<IIII", h, 8)
            secs.append((rva, rawsize, raw))
        def read(addr, size):
            for rva, length, raw in secs:
                if rva <= addr and addr+size <= rva+length:
                    f.seek(raw+addr-rva)
                    return f.read(size)
            raise AssertionError(f"Unmapped RVA {addr:x}")
        signatures = [
            (0x146904, "e8d78152004889f1"),
            (0x172306, "f6401401751b"),
            (0x172313, "f64028017533"),
            (0x19ddc0, "4157415641545657534883ec284989d6"),
            (0x350fb0, "5541574156415541545657534881ec9803000048"),
            (0x351c50, "56448b89900000004121d1488b41684c8b51784d"),
            (0x3571c0, "56574883ec2889d64889cf4881c190050000488b"),
            (0x357250, "5541574156415541545657534881ecf800000048"),
            (0x384250, "5541565657534881ecd0010000488dac24800000"),
            (0x384285, "41878600060000"),
            (0x3851c0, "554157415641545657534883ec70488d6c247048c745f8fe"),
            (0x385292, "b8010000004187870406000085c075ee458bb798000000418d043631c985c00f4fc881f97f969800b87f9698000f42c1"),
            (0x385297, "41878704060000"),
            (0x6256ec, "488b8910020000"),
            (0x625709, "8b4040"),
            (0x641138, "c6473c00c5fa104730c5fa5c4734"),
            (0x65aa20, "5657534883ec3083fa03"),
            (0x65aa3f, "83bcb98002000000"),
            (0x66b33e, "c68401cc1c000001"),
            (0x66fbf3, "448b4db8"),
            (0x66fc0f, "c5f9efc0c4c17a7f463cc4c17a7f462c49c7464b0000000041c646530141c746540000000041c646610041884660"),
            (0x67030e, "45894e44"),
            # Placement manager call context, corresponding callee, and CreateObject TLS/manager gates.
            (0x67619b, "4889da"),
            (0x6761a3, "807e0c00"),
            (0x97fc46, "488955b84889ce4c8b7920"),
            (0x231c48, "80b83916000000"),
            (0x231c55, "80bf1802000000"),
            (0x69f710, "56534881ec88000000c5f82974247080"),
            (0x75e410, "4156565755534881ec00010000c57829"),
            (0x75f700, "564881ecd0000000c57829bc24c00000"),
            (0x76a7d0, "5657534881ec800000004c89c689d7"),
            (0x76b740, "5541574156415541545657534881ece8"),
            (0x79b930, "534883ec4089d3e8948effff488b0d"),
            (0x7a48a0, "56574883ec4889d64889cf488b0556a05a07"),
            (0x7b6d50, "41574156415541545657534883ec20f0"),
            (0x7b7693, "4c8b41204d8b48284d85c97412498991a00300004c898aa80300004c8b412049895028"),
            (0x94ea10, "4c8b41104d8b480841807919004c89c0"),
            (0x97a860, "488b4160c4c279184008"),
            (0x9d0150, "4157415641554154565755534881ecc8000000c5"),
            (0x9d3140, "554157415641545657534881ecb0010000488dac"),
            (0x9dbc70, "5541574156415541545657534881ec4804000048"),
            (0x9dbd04, "4584ff0f84a5000000c78610c8010000"),
            (0x9dbde4, "ff9040040000898584030000"),
            (0x9dd48b, "e890da5a01"),
            (0x9dd4a7, "c5fa1186d802000048ba00"),
            (0x9dd96d, "8b8ef0000000f7c10000010075344883c028f7c100000400"),
            (0x9df580, "5541574156415541545657534881ec3801000048"),
            (0x9df5de, "f782ec00000000100010740d"),
            (0x9e78aa, "8986fc010000488b0a4885c90f8489000000488b01ff501883e0"),
            (0x9f2f08, "c5fa1080c0590000f680405b00008074"),
            (0xa09600, "554157415641545657534883ec70488d6c247048"),
            (0xa3b736, "488b4604488986f05e0000"),
            (0xa84a70, "5657534883ec604889ce488b4108488b088b4914894e1883"),
            (0xa852d0, "564883ec20488b4108488b00488b4028488b40184885c074"),
            (0xa85440, "56574883ec28488b4108488b00488b4028488b40184885c0"),
            (0xa855b0, "56574883ec28488b4108488b00488b4028488b40184885c0"),
            (0xa85670, "56574883ec484889ce488b4108488b00488b4028488b4018"),
            (0xa85890, "56574883ec28488b4108488b00488b4028488b40184885c0"),
            (0xa85950, "56574883ec3889d74889ce"),
            (0xa99ed0, "56574883ec284889ce488b4108488b00488b4028488b4018"),
            (0xb0e1d0, "5541574156415541545657534881ec680100"),
            (0xb31b80, "56574883ec284889ce8b8950ce0100"),
            (0xb31c30, "488d81b0530100c3"),
            (0xb3d751, "488d8e40060000"),
            (0xb4a100, "4157415641554154565755534881ecf8"),
            (0xb4b17d, "488b8080000000"),
            (0xb4f410, "564883ec204889cee8d3720900c5f828"),
            (0xb626b9, "418d40ff83f806b803000000410f42c08991d81500008981dc150000"),
            (0xb62eba, "c787b809000002000000"),
            (0xbd5945, "c5fa1080d8590000f680405b00008074"),
            (0xbf0060, "564883ec704889ce488b0d"),
            (0xbf006f, "488b4628488b4018"),
            (0xbf4200, "4881ec980000004989d18b8424c00000008b"),
            (0xbf4490, "4881ec880000004889d08b9424b0000000c5"),
            (0xbf4500, "4881eca80000004889d08b15"),
            (0xbf45a0, "5541574156415541545657534881ec28010000488dac2480"),
            (0xbf4c30, "4881ec880000004889d08b9424b000000044"),
            (0xbf50e0, "4881ec980000004889d08b9424c0000000c5"),
            (0x2000530, "5541574156415541545657534881ecd800000048"),
            (0x200058b, "488b47084c8b30498b064c89"),
            (0x2000bd6, "ff90a8000000c5f82e05"),
            (0x2a9f870, "565755534883ec284489cf4489c689d54889cb48"),
            (0x33e7140, "55415741565657534881eca8030000488dac2480"),
            (0xbf5210, "4881ec980000004d89c14189d08b8424c800"),
            (0xbf98d0, "5541574156415541545657534881ec980000"),
            (0xc02bce, "488b0d7bb81407440fb68734080000e8"),
            (0xc7b270, "564883ec40448844242b8954242c0fb6"),
            (0xd5a541, "8b400483f803"),
            (0xd5e65b, "8b88480100008b4638ba02000000"),
            (0x1b356b3, "488b0d56922106"),
            (0x1b3570b, "488b0dfe912106"),
            (0x1c21050, "5556574883ec70488d6c247048c745f8feffffff488b0d75"),
            (0x1c21064, "488b0d75d812068bb16c070000f7c600"),
            (0x1f8a9b7, "ff90100a0000c5fa1078144c"),
            (0x1f8af20, "5657534883ec70c5f8297424604889d74889cbc5"),
            (0x1f8aff7, "c5fa108e74590000f686405b00008074"),
            (0x1f8b540, "8b87f0000000c4417828d1a802"),
            (0x1f8b7d8, "8b87f0000000c4410a59edc53258f7c57829cfa900000200"),
            (0x1f8b9b8, "8b87f0000000c4412259ddc57829c8a820"),
            (0x1f8bd9c, "f687f000000008c57829c80f84db000000f6"),
            (0x1fbd2f0, "488b41104531c94829d04c0f43c8"),
            (0x20009ee, "3d00e1f505720fc786d4000000ffe0f505b8ffe0f505"),
            (0x2000bd3, "4889f2ff90a8000000c5f82e050076a6"),
            (0x2000f84, "488b074989e84889f94889f24531c9ff5078"),
            (0x2000fa4, "81bed400000000e1f505720ac786d4000000ffe0f50583bebc020000ff750ac786bc020000ffe0f505"),
            (0x2000ff6, "486396d4000000498b064c89f1ff5050"),
            (0x20016ac, "c74424400000803f"),
            (0x20016ba, "896c2420"),
            (0x20016d2, "88442445"),
            (0x2001712, "0f9344244c"),
            (0x2014e9c, "488d8d58020000ba01510f004531c0e820808e00488b8558"),
            (0x201d313, "807e3c007432c5fa104634"),
            (0x201d346, "c5fa114634"),
            (0x201d44d, "c5fa104634c5f82e0526c9a4020f8768"),
            (0x2024870, "5541574156415541545657534881ecf8"),
            (0x20275d0, "80b92405000000740ac5fa108628050000"),
            (0x20275e3, "c5fa104630c5fa5c4634c680dc0a000001c4e1fa2cc88988c80a00008988cc0a0000"),
            (0x207c960, "564883ec50c5f8297c2440c5f829742430"),
            (0x2082300, "5657534883ec70c5f8297c2460c5f829"),
            (0x2095cc0, "5541574156415541545657534881ecc8"),
            (0x2095cf7, "803d36393d0501"),
            (0x2095dce, "c5fa1077204531ffeb640fb64f2684c9"),
            (0x2095dfa, "c5fa104f20410f94c70fb64f27c5fa10"),
            (0x20967e1, "c5fa59c6c5f259cec4c17a11857c010000c4"),
            (0x2098e60, "5657534883ec30833d96dc3c05007468"),
            (0x22e6f63, "4d8b88580700004d3b8860070000"),
            (0x21a44e0, "4156565755534883ec204489c74989d6e85bee62"),
            (0x439537, "4889f141b80000000c4883c4285f5e"),
            (0x237a000, "5541565657534881ec80000000488dac24800000"),
            (0x2c6b6be, "833d53f06304007f28488d0d2df7620331d2e82be970ff85"),
            (0x2c6bc48, "833dc9ea6304007e31f605c4ea6304017528488d"),
            (0x2114020, "4157415641554154565755534883ec48"),
            (0x211407e, "448ba6980000004d85e40f84da000000"),
            (0x2114525, "c5fa104630c5fa114578"),
            (0x211ae60, "c5fa10863c010000498b4620c5fa1180"),
            (0x211b001, "488b4838"),
            (0x21c7c43, "c744242800020a01c744242c0a000000488d05720c100448"),
            (0x21c7d1d, "c744242800040a01c744242c0b000000488d05c4d6180448"),
            (0x21c93bb, "c744242801030a01c744242c0b000000488d056099180448"),
            (0x21d876f, "c744242862510f00c744242c0a000000488d0562"),
            (0x2250790, "899148010000c3"),
            (0x23d9429, "664183f8ff7c2a488b5020837a5000752048837a5800751948837a60007512837a4803750c837a7000750666c74636feff"),
            (0x23dc335, "c5ca5931488b4020c5ca598054010000"),
            (0x263b390, "56574883ec584889ce8b0a85c9"),
            (0x263b460, "c686a80100000166c786140300000100"),
            (0x2667c70, "564883ec30c5f829742420c5f828f14889ce488b89580200"),
            (0x2667dc0, "564883ec40c5f829742430c5f828f14889ceb20341b001e8"),
            (0x26a590a, "8b81d00a000085c00f84190200002b81c80a0000"),
            (0x27b2288, "498b4528488b4808488b0131d2ff5060"),
            (0x27f8850, "5657534883ec204889d34889cf488d71"),
            (0x28fced0, "5541574156415541545657534881ec88"),
            (0x297fc50, "555657534881ecd8010000488dac2480000000c5f829bd40"),
            (0x297fc85, "c5fa1081ac010000c5f82e05eba00e020f82b0020000c5f0"),
            (0x2c660a0, "83be9422000003"),
            (0x2c6aac5, "83be641f000000"),
            (0x2c6eef0, "56574883ec38c5f829742420bf0100000080b99823000000"),
            (0x2e52cb5, "80bed12d0000000f85c4000000"),
            (0x2e56801, "80bed12d000000756f48"),
            (0x2e66090, "5657534883ec60488b41284883780800"),
            (0x2f7273d, "c5fa108b900a0000c5f82ec80f82"),
            (0x2f72756, "c785e000000049a136dc"),
            (0x2f7d4ca, "c5fa10b1c8240000"),
            (0x3274e79, "02000000"),
            (0x32840ba, "80bf2405000000740ac5fa108728050000"),
            (0x3286537, "488b8010020000"),
            (0x3286543, "0fb6493080f10188483c"),
            (0x328a2f0, "488b0d7923aa048b914404000083c2feb00183fa04"),
            (0x328b130, "8b41203b41380f96c0c3"),
            (0x328b15f, "4c8b491041394108"),
            (0x328b169, "488b4928"),
            (0x3297181, "8b46404883f8030f8757020000488d0d"),
            (0x32980d0, "55415741565657534881ec58010000488dac2480"),
            (0x3374663, "4d8d81400600006683f9ff4c0f4cc0"),
            (0x35aa4b0, "56574883ec38c5f8297424204889ce488b050af27a048b88300b0000"),
            (0x35aa4dc, "8b88200b000039d10f46ca8988200b0000"),
            (0x3a5e8c0, "56534883ec2889d34889ce4881c1a00100004c8d"),
            (0x3f0b163, "488b0de632e4038b95a800000041b0ffe848a047fc"),
            (0x3fe3056, "488b3df3b3d603"),
            (0x47d5080, "48895c2408488974241048897c241855"),
            (0x47d5bc0, "4883ec384c8bc248c744242000000000"),
            (0x629af1e, "636861696e627572737400"),
            (0x62ac64f, "706c6163656d656e745f656e656d795f6d656d62657200"),
            (0x62c88cc, "4e6f726d616c4e7063576561706f6e00"),
            (0x62e5fe8, "42614c797269614372797374616c00"),
            (0x6352ea1, "436f6e74656e74735f42613531303100"),
            (0x6352d32, "4e703033303100"),
            (0x63553f8, "4e703034303000"),
        ]
        for addr, hx in signatures:
            want=bytes.fromhex(hx)
            assert read(addr,len(want)) == want, hex(addr)
        refs = [
            (0x146904, "e8", 5, 0x66eae0),
            (0x1722ff, "488b05", 7, 0x712bec8),
            (0x17230c, "488b05", 7, 0x712bea0),
            (0x172322, "e9", 5, 0x172400),
            (0x172327, "8b05", 6, 0x711a380),
            (0x17232d, "488d0d", 7, 0x5575460),
            (0x172347, "e9", 5, 0x2251e0),
            (0x17234c, "488b0d", 7, 0x7d2c670),
            (0x439530, "488b15", 7, 0x747d710),
            (0x231c35, "8b05", 6, 0x710ad88),
            (0x3852d7, "e8", 5, 0x7ab730),
            (0x65aa36, "488b0d", 7, 0x7d28c10),
            (0x65ede3, "e8", 5, 0x47cb938),
            (0x65ee53, "e8", 5, 0x47cb960),
            (0x66c917, "e8", 5, 0xc7b080),
            (0x66f866, "4c8b35", 7, 0x712be40),
            (0x676194, "488b0d", 7, 0x7bb0e50),
            (0x67619e, "e8", 5, 0x97fc10),
            (0x6d5cbd, "e8", 5, 0x21fcb10),
            (0x6ee15b, "4c8b05", 7, 0x711a548),
            (0x737da2, "e8", 5, 0x76b740),
            (0x8f2a3c, "488b05", 7, 0x7d293c0),
            (0x92cb99, "488b0d", 7, 0x7d29108),
            (0x92cbad, "e8", 5, 0xaa2d40),
            (0x9dd48b, "e8", 5, 0x1f8af20),
            (0x9e86d1, "e8", 5, 0x209e240),
            (0xb13d8c, "e8", 5, 0xa58d70),
            (0xb3d758, "e8", 5, 0x223e3b0),
            (0xb626ee, "e8", 5, 0xb62430),
            (0xc02bce, "488b0d", 7, 0x7d4e450),
            (0xc02bdd, "e8", 5, 0x384250),
            (0xd3b6b8, "e9", 5, 0x229f00),
            (0xd5a53a, "488b05", 7, 0x7d596b0),
            (0xdcc1eb, "e8", 5, 0xd41e40),
            (0xde32af, "488b0d", 7, 0x7d596d0),
            (0x1b356c3, "e8", 5, 0x357250),
            (0x1b3570b, "488b0d", 7, 0x7d4e910),
            (0x1b35724, "e9", 5, 0x350fb0),
            (0x2001829, "e8", 5, 0x2095cc0),
            (0x2095d07, "488b35", 7, 0x7d293c0),
            (0x2098ed8, "488b35", 7, 0x7d293c0),
            (0x2098eff, "488b0d", 7, 0x7d596d0),
            (0x2099047, "e8", 5, 0x949c80),
            (0x209905b, "e9", 5, 0x76a7d0),
            (0x22e6f5c, "4c8b05", 7, 0x7b78e40),
            (0x209e237, "e9", 5, 0x6ff920),
            (0x21a27ee, "8b05", 6, 0x746f950),
            (0x21a35e9, "488d0d", 7, 0x746fa20),
            (0x21a3601, "488d0d", 7, 0x746fab8),
            (0x263a400, "e8", 5, 0x97a860),
            (0x263b411, "e8", 5, 0x6ee150),
            (0x2664666, "e8", 5, 0x2667c70),
            (0x2664688, "e8", 5, 0x2667dc0),
            (0x2f77dfb, "8b15", 6, 0x7d2d320),
            (0x2f77e04, "e8", 5, 0x94ea10),
            (0x3274e73, "c705", 10, 0x7d23390),
            (0x327814a, "488b0d", 7, 0x7d2c670),
            (0x32781ff, "e9", 5, 0x207c960),
            (0x327d414, "4c8d2d", 7, 0x712f900),
            (0x327d481, "4c8b0d", 7, 0x711a548),
            (0x3286530, "488b05", 7, 0x7d596d0),
            (0x328bf6d, "8b0d", 6, 0x7caa0f8),
            (0x3b1900c, "488d05", 7, 0x62ac64f),
            (0x3b1901f, "488d0d", 7, 0x7d2c370),
            (0x3b19035, "e8", 5, 0x231c00),
            (0x3f0b163, "488b0d", 7, 0x7d4e450),
            (0x3f0b173, "e8", 5, 0x3851c0),
            (0x3fe3056, "488b3d", 7, 0x7d4e450),
        ]
        for addr, op, length, expected in refs:
            prefix = bytes.fromhex(op)
            actual = read(addr, length)
            assert actual.startswith(prefix), hex(addr)
            assert addr+length+struct.unpack_from("<i", actual, len(prefix))[0] == expected, hex(addr)
        # Verify the secondary Em2700 ExHp table, not merely a shared prologue.
        table = 0x5e5f078
        image = 0x140000000
        col = struct.unpack("<Q", read(table - 8, 8))[0] - image
        sig, offset, _, td, _, self_rva = struct.unpack("<6I", read(col, 24))
        assert (sig, offset, self_rva) == (1, 0x150, col)
        assert read(td + 16, 13) == b".?AVEm2700@@\0"
        assert struct.unpack("<Q", read(table + 10*8, 8))[0] == image + 0x35aa4b0
        assert struct.unpack("<Q", read(table + 16*8, 8))[0] == image + 0x1fbd2f0
        # Aligned ordinary-hit presentation descriptor fields from the game's caller.
        for addr,hx in [(0x20016ac,"c74424400000803f"),(0x20016ba,"896c2420"),(0x20016d2,"88442445"),(0x2001712,"0f9344244c")]:
            want=bytes.fromhex(hx)
            assert read(addr,len(want)) == want, hex(addr)
    print("PASS executable presentation signatures, caller fields and relative references")
    executable = EXE.read_bytes()
    for element in ("light", "water", "wind", "dark", "fire", "earth"):
        for level in (1, 2, 3):
            assert f"core_chainburst_{element}_lv{level}".encode() + b"\x00" in executable, (element, level)
    print("PASS all 18 original chain-burst audio event strings")

def check_gatekeeper_assets():
    from xml.etree import ElementTree

    def sequence(motion, track):
        rel = f"so/so1100/so1100_{motion}_0_seq_edit_{track}.bxm"
        asset(rel)
        path = CACHE / rel
        xml = path.with_suffix(".xml")
        if not xml.is_file():
            subprocess.run([str(TOOL), "bxm-to-xml", "-i", str(path)], check=True, capture_output=True)
        return ElementTree.parse(xml).findall("./*/Seq")

    for motion, effect, window in ((1101, 29, 0.35), (1102, 30, 0.183333)):
        track = sequence(motion, "effect")
        assert any(int(seq.get("EffDataId")) == 0x10d1200 and int(seq.get("EffNo")) == effect for seq in track)
        attack = sequence(motion, "attack")
        assert attack and all(float(seq.get("EndTime")) == window and seq.get("isSwept") == "1" for seq in attack)

        data = asset(f"effect/savedata/so1200/{effect:04d}.est")
        magic, count, ro, to, _, ts, tn, _ = struct.unpack_from("<4s7I", data, 0)
        assert magic == b"EFF\0" and count > 0
        for r, rb in enumerate(struct.unpack_from(f"<{count}I", data, ro)):
            parts = {}
            for i in range(tn):
                _, tag, size, off = struct.unpack_from("<I4sII", data, to + (r * tn + i) * ts)
                if size:
                    parts[tag] = rb + off
            assert struct.unpack_from("<h", data, parts[b"PART"] + 0x12)[0] == -1, (effect, r)
            if struct.unpack_from("<h", data, parts[b"PART"])[0] == 2:
                assert struct.unpack_from("<h", data, parts[b"FWK "] + 2)[0] != 2, (effect, r)
    assert any(seq.get("Flag0") == "1" and float(seq.get("StartTime")) == 0
               for seq in sequence(1101, "flags"))

    events, has_media = inspect_wwise_bank("so1200_02_00_00")
    assert has_media and {0xe38d8516, 0xe38d8517} <= events  # so1200_atk_swing_m/l
    print("PASS Gatekeeper so1200 #29/#30, sweep and reset tracks, and both Wwise swing events")


def inspect_wwise_bank(name):
    bank = (GAME / f"data/sound/SE/{name}.bnk").read_bytes()
    pos = 0
    events = set()
    has_media = False
    while pos < len(bank):
        tag, size = struct.unpack_from("<4sI", bank, pos)
        pos += 8
        if tag == b"DATA":
            has_media = size > 0
        if tag == b"HIRC":
            cursor = pos + 4
            for _ in range(struct.unpack_from("<I", bank, pos)[0]):
                kind, length, event_id = struct.unpack_from("<BII", bank, cursor)
                cursor += 5 + length
                if kind == 4:
                    events.add(event_id)
        pos += size
    return events, has_media


def check_requested_mastery_assets():
    original_effects = (
        ("em2200", 5030), ("pl0600", 5323), ("em1805", 2110), ("em1805", 2230),
        ("em1800", 18), ("pl1500", 5003), ("pl1400", 2051), ("em7300", 1000),
        ("em2000", 8207), ("em0500", 2094), ("em7100", 56), ("em1801", 2019),
    )
    for bank, effect_id in original_effects:
        name = f"effect/savedata/{bank}/{effect_id:04}.est"
        effect = parse_bytes(asset(name), name)
        assert all(read_i16(record.get("PART"), 0x12) != -3 for record in effect.records), name

    audio_code = (PROJECT / "Native/NativeMasteryAudio.cs").read_text(encoding="utf-8")
    sound_pairs = re.findall(r'MarkerKind\.Mastery\w+ => new\("([^"]+)", "([^"]+)"', audio_code)
    assert len(sound_pairs) >= len(original_effects)
    check_wwise_pairs(sound_pairs)
    print(f"PASS {len(original_effects)} requested Mastery ESTs and {len(sound_pairs)} Wwise event/media pairs")


def check_wwise_pairs(sound_pairs):
    for bank, event in sound_pairs:
        event_id = 2166136261
        for char in event.lower().encode("ascii"):
            event_id = (event_id * 16777619 & 0xffffffff) ^ char
        events, has_media = inspect_wwise_bank(bank)
        if not has_media:
            _, has_media = inspect_wwise_bank(bank + "_m")
        assert event_id in events and has_media, (bank, event, hex(event_id))


def check_yodarha_and_zeta():
    donor = asset("effect/savedata/em7200/2300.est")
    variant = PROJECT / "build/GBFR/data/effect/savedata/em7200/9300.est"
    payload = variant.read_bytes()
    assert payload == build_variant("em7200", 2300, donor)
    swing = parse_bytes(payload, str(variant))
    assert [read_u16(record.get("EMIF"), 8) for record in swing.records] == [5, 3, 10, 10, 10]
    assert sub_effects(swing) == [301, 309, 308]

    rain = loads(asset("system/fsm/pl1600/pl1600_rainoffury_fsm_ingame.msg"))
    attack = rain["AreaEffectAttackAction"]
    assert rain["AreaEffectVFXAction"]["effectId_"] == 5200
    assert rain["AreaEffectSoundSoftCall"]["defineName_"] == "pl1600,ab_02,point_start"
    assert attack["isMultiHit_"] and abs(attack["deleySecond_"] - 0.13) < 0.001
    assert attack["multiHitIntervalSecond_"] == 0.25 and attack["lifeSecond_"] == 1.5
    check_wwise_pairs([
        ("em7200", "em7200_atk_slash_groundcrack"),
        ("pl1600", "pl1600_ab_02_point_start"),
        ("pl1600", "pl1600_ab_02_point_end"),
    ])
    print("PASS Furycane #2300 variant and Rain of Fury's native attack and audio")


def check_audited_mastery_effects():
    code = (PROJECT / "Run/MasteryPresentation.cs").read_text(encoding="utf-8")
    engine = (PROJECT / "Run/SkillMasteries.Engine.cs").read_text(encoding="utf-8")
    bank_rows = (PROJECT / "Run/vfx_catalog.tsv").read_text(encoding="utf-8").splitlines()
    banks = {}
    for row in bank_rows:
        if row.startswith("#"):
            continue
        _, bank, object_id, *_ = row.split("\t")
        banks[int(object_id, 16)] = bank
    mappings = re.findall(
        r'\[MarkerKind\.(\w+)\] = new\((0x[\da-f]+), (0x[\da-f]+|\d+), [\d.]+, MasteryElement\.\w+([^)]*)\)',
        code,
    )
    assert mappings and len(mappings) == code.count("[MarkerKind.")
    inspected = set()

    def effect_asset(rel):
        built = PROJECT / "build/GBFR/data" / rel
        if built.is_file():
            return built.read_bytes()
        return asset(rel)

    def inspect(bank, effect_id):
        if (bank, effect_id) in inspected:
            return
        inspected.add((bank, effect_id))
        rel = f"effect/savedata/{bank}/{effect_id:04}.est"
        effect = parse_bytes(effect_asset(rel), rel)
        assert effect.records, rel
        for record in effect.records:
            part = record.get("PART")
            assert read_i16(part, 0x12) in (-2, -1), (rel, record.index, "unsupported attachment")
            if record.part_type == 2:
                assert read_u32(part, 8) & 0x2000 == 0, (rel, record.index, "camera flag")
        for child in sub_effects(effect):
            inspect(bank, child)

    for marker, object_id, effect_id, options in mappings:
        assert re.search(rf"\bMarkerKind\.{marker}\b", engine), marker
        bank = banks[int(object_id, 16)]
        effect_id = int(effect_id, 0)
        inspect(bank, effect_id)
        if "FollowAnchor: true" in options:
            rel = f"effect/savedata/{bank}/{effect_id:04}.est"
            assert all(read_i16(record.get("PART"), 0x12) == -1
                       for record in parse_bytes(effect_asset(rel), rel).records), rel
    pairs = re.findall(r'SoundBank: "([^"]+)", SoundEvent: "([^"]+)"', code)
    check_wwise_pairs(pairs)
    print(f"PASS {len(mappings)} audited Mastery profiles, {len(inspected)} source/child ESTs, {len(pairs)} FSM sound pairings")

def check_new_vfx_and_roulette():
    for bank, source_id, variant_id in (("em8401", 40, 9040), ("so0300", 200, 9200), ("so0400", 200, 9200)):
        donor = asset(f"effect/savedata/{bank}/{source_id:04d}.est")
        variant = PROJECT / f"build/GBFR/data/effect/savedata/{bank}/{variant_id:04d}.est"
        payload = variant.read_bytes()
        assert payload == build_variant(bank, source_id, donor), (bank, variant_id)
        parsed = parse_bytes(payload, str(variant))
        assert parsed.records, (bank, variant_id)
        for record in parsed.records:
            part = record.get("PART")
            assert read_i16(part, 0x12) in (-2, -1), (bank, variant_id, record.index)
            if record.part_type == 2:
                assert read_u32(part, 8) & 0x2000 == 0, (bank, variant_id, record.index)
        if bank == "em8401":
            assert len(parsed.records) == 65, len(parsed.records)
    check_wwise_pairs([
        ("em8400_02_00_00", "em8400_atk_spbeam_ground_hit"),
        ("so0300_02_00_00", "so0300_summon"),
        ("so0400_02_00_00", "so0400_summon"),
    ])
    with EXE.open("rb") as f:
        f.seek(0x3c)
        pe = struct.unpack("<I", f.read(4))[0]
        f.seek(pe + 4)
        nsec = struct.unpack_from("<H", f.read(20), 2)[0]
        f.seek(pe + 4)
        hdr = f.read(20)
        f.seek(pe + 24 + struct.unpack_from("<H", hdr, 16)[0])
        secs = [struct.unpack_from("<IIII", f.read(40), 8)[1:] for _ in range(nsec)]
        want = bytes.fromhex("C744242800B10F00C744242C0A000000488D05D60C110448")
        for rva, rawsize, raw in secs:
            if rva <= 0x21dad03 and 0x21dad03 + len(want) <= rva + rawsize:
                f.seek(raw + 0x21dad03 - rva)
                assert f.read(len(want)) == want, "BaRoulette signature mismatch"
                break
        else:
            raise AssertionError("Unmapped RVA 0x21dad03")
    print("PASS em8401 #9040 (65 recs, jid remapped), so0300/so0400 #9200, Wwise pairs, and BaRoulette PE signature")


def check_assets():
    check_gatekeeper_assets()
    check_requested_mastery_assets()
    check_yodarha_and_zeta()
    check_audited_mastery_effects()
    check_new_vfx_and_roulette()
    doc=loads(asset("system/fsm/em8000/em8000_ex_attack_fall_sword_shot_fsm_ingame.msg"))
    found=set()
    def walk(o):
        if isinstance(o,Map):
            for k,v in o.pairs:
                if str(k)=="ShotVfxAction":
                    found.add((int(v["effectObjId_"]),int(v["effectId_"])))
                walk(v)
        elif isinstance(o,list):
            for v in o: walk(v)
    walk(doc)
    assert {(0x28000,5500),(0x28000,5520)} <= found
    for effect in (5500,5520):
        data=asset(f"effect/savedata/em8000/{effect}.est")
        assert data[:4] == b"EFF\0"
        _,count,ro,to,_,ts,tn,_=struct.unpack_from("<4s7I",data,0)
        assert count>0
        for r,rb in enumerate(struct.unpack_from(f"<{count}I",data,ro)):
            parts={}
            for i in range(tn):
                _,tag,size,off=struct.unpack_from("<I4sII",data,to+(r*tn+i)*ts)
                if size:parts[tag]=(rb+off,size)
            if b"PART" in parts and b"FWK " in parts and struct.unpack_from("<h",data,parts[b"PART"][0])[0]==2:
                mode,sub=struct.unpack_from("<hh",data,parts[b"FWK "][0]+2)
                assert mode != 2, (effect,sub)
        print(f"PASS Lapide native EST {effect}: {count} records; no own-bank nested subeffects")
    for effect in (5211, 5217, 5210, 5216):
        data = asset(f"effect/savedata/em8300/{effect}.est")
        assert data[:4] == b"EFF\0"
        _, count, ro, to, _, ts, tn, _ = struct.unpack_from("<4s7I", data, 0)
        assert count > 0
        subs = set()
        for r, rb in enumerate(struct.unpack_from(f"<{count}I", data, ro)):
            parts = {}
            for i in range(tn):
                _, tag, size, off = struct.unpack_from("<I4sII", data, to + (r * tn + i) * ts)
                if size:
                    parts[tag] = (rb + off, size)
            if b"PART" in parts and b"FWK " in parts and struct.unpack_from("<h", data, parts[b"PART"][0])[0] == 2:
                mode, sub = struct.unpack_from("<hh", data, parts[b"FWK "][0] + 2)
                if mode == 2:
                    subs.add(sub)
        for sub in sorted(subs):
            sub_data = asset(f"effect/savedata/em8300/{sub}.est")
            assert sub_data[:4] == b"EFF\0", (effect, sub)
        print(f"PASS World Sphere native em8300 EST {effect}: {count} records; nested own-bank subs {sorted(subs)} verified")
    new_spell_ests = [
        ("em8300", 4090, False), ("em8300", 4089, False),
        ("em8300", 2024, False), ("em8300", 2702, False), ("em8300", 3034, False),
        ("em8300", 4232, False), ("em8300", 8051, False), ("em8300", 8049, False),
        ("em3100", 4019, True), ("em3100", 4014, True),
    ]
    for bank, effect, follow_player in new_spell_ests:
        data = asset(f"effect/savedata/{bank}/{effect:04d}.est")
        parsed = parse_bytes(data, f"{bank}/{effect:04d}.est")
        assert parsed.records, (bank, effect)
        for record in parsed.records:
            part = record.get("PART")
            jid = read_i16(part, 0x12)
            assert jid == -1 if follow_player else jid in (-2, -1), (bank, effect, jid)
            if record.part_type == 2:
                assert (read_u32(part, 8) & 0x2000) == 0, (bank, effect, "camera flag")
        assert not sub_effects(parsed), (bank, effect, "unexpected subeffects")
    print(f"PASS all {len(new_spell_ests)} new active spell ESTs (Event Horizon, Prism Fracture, Stormcaller, Resonance Ring) verified")
    rune_ests = [
        ("pl0400", 5023), ("pl0400", 5010), ("pl0400", 512),
        ("pl1900", 5540), ("pl1900", 5555),
        ("pl2100", 5502),
        ("pl2900", 11), ("pl2900", 221), ("pl2900", 5441),
        ("pl0800", 5341), ("pl0800", 5342),
        ("em7200", 5801),
        ("pl0000", 5200),
    ]
    for bank, effect in rune_ests:
        data = asset(f"effect/savedata/{bank}/{effect:04d}.est")
        assert data[:4] == b"EFF\0", (bank, effect)
        _, count, ro, to, _, ts, tn, _ = struct.unpack_from("<4s7I", data, 0)
        assert count > 0, (bank, effect)
        for r, rb in enumerate(struct.unpack_from(f"<{count}I", data, ro)):
            parts = {}
            for i in range(tn):
                _, tag, size, off = struct.unpack_from("<I4sII", data, to + (r * tn + i) * ts)
                if size:
                    parts[tag] = (rb + off, size)
            if b"PART" in parts and b"FWK " in parts and struct.unpack_from("<h", data, parts[b"PART"][0])[0] == 2:
                mode, sub = struct.unpack_from("<hh", data, parts[b"FWK "][0] + 2)
                assert mode != 2, (bank, effect, sub)
    print(f"PASS all {len(rune_ests)} dedicated character/boss Rune skill ESTs verified (no missing own-bank nested subeffects)")
    mastery_ests = [
        ("pl1400", 5200), ("pl1400", 5300),
        ("pl1800", 5400), ("pl1800", 5100),
        ("pl2200", 5800), ("pl2200", 6200),
        ("pl1600", 5300), ("pl1600", 5400),
        ("pl2400", 1100),
        ("core", 52),
        ("pl2700", 5632),
        ("pl0500", 3100), ("pl0500", 5710),
        ("em2000", 8114), ("em2000", 8116),
        ("em7700", 5000), ("em7700", 2400),
        ("em3100", 5000), ("em3100", 7000),
        ("so9200", 2100), ("so9200", 2200),
        ("so4b00", 110),  ("so4b00", 112),
        # 2026-11-28 hero-matched Masteries (Siegfried, Katalina, Rackam, Io)
        ("em0005", 18), ("em0005", 3002),
        ("em2200", 2090),
        ("em7300", 2020), ("em7300", 1000),
        ("pl0500", 1051),
        ("pl0300", 5510), ("pl0300", 5520),
        ("pl0400", 5075), ("pl0400", 5076), ("pl0400", 5040),
        ("pl0400", 5023), ("pl0400", 5010),  # Io's own Explosion / Lightning, shared with the Io Runes by design
    ]
    hero_own_rune_shares = {("pl0400", 5023), ("pl0400", 5010)}
    spell_and_rune = set(rune_ests) | {
        ("em8000", 5500), ("em8000", 5520),
        ("so1200", 29), ("so1200", 30),
        ("so4a00", 11), ("so4a00", 12), ("so4a00", 100), ("so4a00", 101),
        ("em8300", 5211), ("em8300", 5217), ("em8300", 5210), ("em8300", 5216),
    }
    assert len(set(mastery_ests)) == 36 and not ((set(mastery_ests) - hero_own_rune_shares) & spell_and_rune), "Mastery EST overlap detected"
    for bank, effect in mastery_ests:
        data = asset(f"effect/savedata/{bank}/{effect:04d}.est")
        assert data[:4] == b"EFF\0", (bank, effect)
        _, count, ro, to, _, ts, tn, _ = struct.unpack_from("<4s7I", data, 0)
        assert count > 0, (bank, effect)
        for r, rb in enumerate(struct.unpack_from(f"<{count}I", data, ro)):
            parts = {}
            for i in range(tn):
                _, tag, size, off = struct.unpack_from("<I4sII", data, to + (r * tn + i) * ts)
                if size:
                    parts[tag] = (rb + off, size)
            if b"PART" in parts:
                po = parts[b"PART"][0]
                ptype, life, life_rand = struct.unpack_from("<hHH", data, po)
                flags = struct.unpack_from("<I", data, po + 8)[0]
                jid = struct.unpack_from("<h", data, po + 0x12)[0]
                assert jid != -3, (bank, effect, jid)
                assert life < 60000 and life_rand < 60000, (bank, effect, life, life_rand)
                if ptype == 2 and b"FWK " in parts:
                    assert (flags & 0x2000) == 0, (bank, effect, hex(flags))
                    mode, sub = struct.unpack_from("<hh", data, parts[b"FWK "][0] + 2)
                    assert mode != 2, (bank, effect, sub)
    print(f"PASS all {len(mastery_ests)} dedicated Hero/Boss/Summon Mastery ESTs verified (no overlap, no own-bank subs, no camera-lock)")

def check_ui_cues():
    import uisounds
    objs, _ = uisounds.read_banks()
    names = set()
    for source in (PROJECT / "Run/UiCue.cs", PROJECT / "Run/RollReveal.cs"):
        names |= set(re.findall(r'"(ui_(?:system|battle)_\w+)"', source.read_text(encoding="utf-8")))
    assert len(names) >= 17, names
    for name in names:
        kind, _, bank = objs[uisounds.fnv(name)][:3]
        assert kind == 4 and bank == "ui.bnk", (name, kind, bank)
    strays = [str(f.relative_to(PROJECT)) for folder in ("Run", "Ui") for f in (PROJECT / folder).glob("*.cs")
              if f.name not in ("UiCue.cs", "RollReveal.cs") and re.search(r'"ui_(system|battle)_', f.read_text(encoding="utf-8"))]
    assert not strays, ("cue names outside the shared list", strays)
    print(f"PASS all {len(names)} interface sounds are real events in ui.bnk")

def check_ui_tokens():
    """Every colour and font size the overlay draws with comes from SurvivorOverlay.Tokens.cs."""
    # White and black, alpha masks, two hash seeds and two DXGI error codes are not design colours.
    allowed = {"ffffffff", "ff000000", "00ffffff", "5bd1e995", "2c1b3c6d", "27d4eb2d", "887a0005", "887a0007"}
    strays = []
    for path in sorted((PROJECT / "Ui").glob("SurvivorOverlay*.cs")):
        if path.name == "SurvivorOverlay.Tokens.cs":
            continue
        for number, line in enumerate(path.read_text(encoding="utf-8-sig").splitlines(), 1):
            code = line.split("//")[0]
            if any(m.lower() not in allowed for m in re.findall(r"0x([0-9A-Fa-f]{8})(?![0-9A-Fa-f])", code)) \
                    or re.search(r"\b_(?:small|body|title)\w*, *\d", code) and "Inject(" not in code:
                strays.append(f"{path.name}:{number}")
    assert not strays, ("colour or font size outside the shared tokens", strays)
    print("PASS every overlay colour and font size comes from the shared tokens")

if __name__ == "__main__":
    check_ui_tokens()
    check_pe()
    check_assets()
    check_ui_cues()
