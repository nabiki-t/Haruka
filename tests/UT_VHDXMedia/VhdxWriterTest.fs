//=============================================================================
// Haruka Software Storage.
// VhdxWriterTest.fs : Test cases for VhdxWriter class.
//

//=============================================================================
// Namespace declaration

namespace Haruka.Test.UT.VHDXMedia

//=============================================================================
// Import declaration

open System
open System.IO
open System.Threading
open System.Threading.Tasks
open System.Text
open System.Collections.Generic

open Xunit

open Haruka.Constants
open Haruka.Commons
open Haruka.Media.VhdxUtil
open Haruka.Test

//=============================================================================
// Type definitions

//=============================================================================
// Class implementation

type VhdxWriter_Test () =

    [<Fact>]
    member _.BuildFreeList_Fail_001() =
        let wstr = VhdxTestFunc.GenStructures 0x100000u 0x100000u 0x100000UL Blocksize.BS_512 false
        let str = {
            wstr with
                VDI.PayloadBlockSize = 0u;
        }
        let r = Assert.Throws<VhdxMediaException>( fun () ->
            VhdxWriter.BuildFreeList str str.LastFileSize_AtLoaded 1UL |> ignore
        )
        Assert.StartsWith( "Unexpected the payload block size value", r.Message )

    [<Fact>]
    member _.BuildFreeList_Fail_002() =
        let wstr = VhdxTestFunc.GenStructures 0x100000u 0x100000u 0x100000UL Blocksize.BS_512 false
        let str = {
            wstr with
                LastFileSize_AtLoaded = 18014398501093377UL;
        }
        let r = Assert.Throws<VhdxMediaException>( fun () ->
            VhdxWriter.BuildFreeList str str.LastFileSize_AtLoaded 1UL |> ignore
        )
        Assert.StartsWith( "The file is too large to build the free-space bitmap", r.Message )

    [<Theory>]
    [<InlineData( 0xFFFFFFFFFFF00000UL, 0x100000u )>]
    member _.BuildFreeList_Fail_003 ( offset : uint64 ) ( length : uint32 ) =
        let wstr = VhdxTestFunc.GenStructures 0x100000u 0x100000u 0x100000UL Blocksize.BS_512 false
        let str = {
            wstr with
                ImmHeader.LogOffset = offset;
                ImmHeader.LogLength = length;
        }
        let r = Assert.Throws<VhdxMediaException>( fun () ->
            VhdxWriter.BuildFreeList str str.LastFileSize_AtLoaded 1UL |> ignore
        )
        Assert.StartsWith( "Unexpected the log offset or the log length value", r.Message )

    [<Fact>]
    member _.BuildFreeList_Fail_004() =
        let wstr = VhdxTestFunc.GenStructures 0x100000u 0x100000u 0x100000UL Blocksize.BS_512 false
        let str = {
            wstr with
                Region.Entries =
                    wstr.Region.Entries
                    |> List.map ( fun e -> { e with FileOffset = UInt64.MaxValue - 0x0FFFFUL } )
        }
        let r = Assert.Throws<VhdxMediaException>( fun () ->
            VhdxWriter.BuildFreeList str str.LastFileSize_AtLoaded 1UL |> ignore
        )
        Assert.StartsWith( "Unexpected the region offset or the region length value", r.Message )

    [<Fact>]
    member _.BuildFreeList_Fail_005() =
        let wstr = VhdxTestFunc.GenStructures 0x100000u 0x100000u 0x100000UL Blocksize.BS_512 false
        let str = {
            wstr with
                BAT.SectorBitmap = [|
                    for i in 0UL .. wstr.BAT.SectorBitmapBlockCount - 1UL do
                        yield {
                            wstr.BAT.SectorBitmap.[ int i ] with
                                SBState = BatEntryStateSB.SectorBitmapPresent;
                                FileOffset = UInt64.MaxValue - 0x0FFFFUL;
                        }
                |];
        }
        let r = Assert.Throws<VhdxMediaException>( fun () ->
            VhdxWriter.BuildFreeList str str.LastFileSize_AtLoaded 1UL |> ignore
        )
        Assert.StartsWith( "Unexpected the sector bitmap offset value", r.Message )

    [<Fact>]
    member _.BuildFreeList_Fail_006() =
        let wstr = VhdxTestFunc.GenStructures 0x100000u 0x100000u 0x100000UL Blocksize.BS_512 false
        let str = {
            wstr with
                BAT.Payloads = [|
                    for i in 0UL .. wstr.BAT.PayloadBlockCount - 1UL do
                        yield {
                            wstr.BAT.Payloads.[ int i ] with
                                FileOffset = UInt64.MaxValue - 0x0FFFFFUL;
                        }
                |];
        }
        let r = Assert.Throws<VhdxMediaException>( fun () ->
            VhdxWriter.BuildFreeList str str.LastFileSize_AtLoaded 1UL |> ignore
        )
        Assert.StartsWith( "Unexpected the payload block offset value", r.Message )

    [<Fact>]
    member _.BuildFreeList_Fail_007() =
        let wstr = VhdxTestFunc.GenStructures 0x100000u 0x100000u 0x100000UL Blocksize.BS_512 false
        let r = Assert.Throws<VhdxMediaException>( fun () ->
            VhdxWriter.BuildFreeList wstr 0UL 1UL |> ignore
        )
        Assert.StartsWith( "File size too small", r.Message )

    [<Fact>]
    member _.BuildFreeList_PayloadNotPresent_001() =
        let wstr = VhdxTestFunc.GenStructures 0x100000u 0x100000u 0xF00000UL Blocksize.BS_512 false
        let str = {
            wstr with
                BAT.Payloads = [|
                    { BatEntryIndex = 0UL; State = BatEntryStatePB.PayloadNotPresent; FileOffset = 0x400000UL };
                    { BatEntryIndex = 0UL; State = BatEntryStatePB.PayloadUndefined; FileOffset = 0x600000UL };
                    { BatEntryIndex = 0UL; State = BatEntryStatePB.PayloadZero; FileOffset = 0x800000UL };
                    { BatEntryIndex = 0UL; State = BatEntryStatePB.PayloadUnapped; FileOffset = 0xA00000UL };
                    { BatEntryIndex = 0UL; State = BatEntryStatePB.PayloadFullyPresent; FileOffset = 0xC00000UL };
                    { BatEntryIndex = 1UL; State = BatEntryStatePB.PayloadPartiallyPresent; FileOffset = 0xE00000UL };
                |];
                LastFileSize_AtLoaded = 0xF00000UL;
            }
        let r = VhdxWriter.BuildFreeList str str.LastFileSize_AtLoaded 10UL
        let exp = [|
            0x400000UL;
            0x500000UL;
            0x600000UL;
            0x700000UL;
            0x800000UL;
            0x900000UL;
            0xA00000UL;
            0xB00000UL;
            0xD00000UL;
        |]
        Assert.True(( exp = r ))

    [<Fact>]
    member _.BuildFreeList_SectorBitmapNotPresent_001() =
        let wstr = VhdxTestFunc.GenStructures 0x100000u 0x100000u 0x800000UL Blocksize.BS_512 false
        let str = {
            wstr with
                BAT.SectorBitmap = [|
                    { BatEntryIndex = 0UL; SBState = BatEntryStateSB.SectorBitmapNotPresent;  FileOffset = 0x400000UL;  Bitmap = [||] };
                    { BatEntryIndex = 0UL; SBState = BatEntryStateSB.SectorBitmapPresent;  FileOffset = 0x600000UL;  Bitmap = [||] };
                |]
                BAT.Payloads = [||]
                LastFileSize_AtLoaded = 0x800000UL;
            }
        let r = VhdxWriter.BuildFreeList str str.LastFileSize_AtLoaded 10UL
        let exp = [|
            0x400000UL;
            0x500000UL;
            0x700000UL;
        |]
        Assert.True(( exp = r ))


    static member m_BuildFreeList_001_data : obj[][] = [|
        [|
            [| 0x500000UL; 0x700000UL; 0x900000UL; |];
            0xA00000UL;
            10UL;
            [| 0x400000UL; 0x600000UL; 0x800000UL; |];
        |];
        [|
            [| 0x600000UL; 0x700000UL; |];
            0xA00000UL;
            10UL;
            [| 0x400000UL; 0x500000UL; 0x800000UL; 0x900000UL; |];
        |];
        [|
            [| 0xB00000UL; 0xC00000UL; |];
            0xB00000UL;
            3UL;
            [| 0x400000UL; 0x500000UL; 0x600000UL; |];
        |];
        [|
            [| 0x400000UL; 0x500000UL; 0x600000UL; |];
            0x700000UL;
            3UL;
            [||];
        |];
        [|
            [||];
            0xA00000UL;
            0UL;
            [||];
        |];
        [|
            [||];
            0xA00000UL;
            6UL;
            [| 0x400000UL; 0x500000UL; 0x600000UL; 0x700000UL; 0x800000UL; 0x900000UL; |];
        |];
        [|
            [||];
            0xA00000UL;
            7UL;
            [| 0x400000UL; 0x500000UL; 0x600000UL; 0x700000UL; 0x800000UL; 0x900000UL; |];
        |];
        [|
            [| 0x580000UL; 0x880000UL; |];
            0xA00000UL;
            10UL;
            [| 0x400000UL; 0x700000UL; |];
        |];
        [|
            [| 0x400000UL; 0x500000UL; 0x600000UL; 0x700000UL; 0x800000UL; |];
            0xA80000UL;
            10UL;
            [| 0x900000UL; |];
        |];
    |]

    [<Theory>]
    [<MemberData( "m_BuildFreeList_001_data" )>]
    member _.BuildFreeList_PayloadBlock_001 ( interval : uint64[] ) ( fsize : uint64 ) ( maxcnt : uint64 ) ( rxpr : uint64 [] ) =
        let str = VhdxTestFunc.GenStructures 0x100000u 0x100000u 0xA00000UL Blocksize.BS_512 false
        let str2 = {
            str with
                BAT.Payloads = [|
                    for i in interval do
                        yield {
                            BatEntryIndex = 0UL;
                            State = BatEntryStatePB.PayloadFullyPresent;
                            FileOffset = i;
                        }
                |];
                LastFileSize_AtLoaded = fsize;
        }
        let r = VhdxWriter.BuildFreeList str2 str2.LastFileSize_AtLoaded maxcnt
        Assert.True(( rxpr = r ))

    [<Theory>]
    [<MemberData( "m_BuildFreeList_001_data" )>]
    member _.BuildFreeList_SectorBitmap_001 ( interval : uint64[] ) ( fsize : uint64 ) ( maxcnt : uint64 ) ( rxpr : uint64 [] ) =
        let str = VhdxTestFunc.GenStructures 0x100000u 0x100000u 0xA00000UL Blocksize.BS_512 false
        let str2 = {
            str with
                BAT.Payloads = [|
                |];
                BAT.SectorBitmap = [|
                    for i in interval do
                        yield {
                            BatEntryIndex = 0UL;
                            SBState = BatEntryStateSB.SectorBitmapPresent;
                            Bitmap = [||];
                            FileOffset = i;
                        }
                |];
                LastFileSize_AtLoaded = fsize;
        }
        let r = VhdxWriter.BuildFreeList str2 str2.LastFileSize_AtLoaded maxcnt
        Assert.True(( rxpr = r ))

    static member m_BuildFreeList_DifferentBlockSize_001_data : obj[][] = [|
        [|
            0x200000u;
            0xA00000UL;
            [| 0x400000UL; 0x800000UL |];
            0xA00000UL;
            10UL;
            [| 0x600000UL |];
        |];
        [|
            0x200000u;
            0xA00000UL;
            [||];
            0xA00000UL;
            10UL;
            [| 0x400000UL; 0x600000UL; 0x800000UL |];
        |];
        [|
            0x400000u;
            0x1000000UL;
            [| 0x400000UL; 0xC00000UL |];
            0x1000000UL;
            10UL;
            [| 0x800000UL |];
        |];
    |]

    [<Theory>]
    [<MemberData( "m_BuildFreeList_DifferentBlockSize_001_data" )>]
    member _.BuildFreeList_DifferentBlockSize_001 ( payloadBlockSize : uint32 ) ( virtualDiskSize : uint64 ) ( interval : uint64[] ) ( fsize : uint64 ) ( maxcnt : uint64 ) ( rxpr : uint64 [] ) =
        let str = VhdxTestFunc.GenStructures 0x100000u payloadBlockSize virtualDiskSize Blocksize.BS_512 false
        let str2 = {
            str with
                BAT.Payloads = [|
                    for i in interval do
                        yield {
                            BatEntryIndex = 0UL;
                            State = BatEntryStatePB.PayloadFullyPresent;
                            FileOffset = i;
                        }
                |];
                LastFileSize_AtLoaded = fsize;
        }
        let r = VhdxWriter.BuildFreeList str2 str2.LastFileSize_AtLoaded maxcnt
        Assert.True(( rxpr = r ))

    static member m_UpdatePBForAllocate_001_data : obj[][] = [|
        [| BatEntryStatePB.PayloadFullyPresent; |];
        [| BatEntryStatePB.PayloadPartiallyPresent; |];
    |]

    [<Theory>]
    [<MemberData( "m_UpdatePBForAllocate_001_data" )>]
    member _.UpdatePBForAllocate_001 ( stat : BatEntryStatePB ) =
        let str = VhdxTestFunc.GenStructures 0x100000u 0x100000u 0xA00000UL Blocksize.BS_512 false
        str.BAT.Payloads.[0] <- {
            str.BAT.Payloads.[0] with
                State = stat;
        }
        use e = [||] |> Array.toSeq |> _.GetEnumerator()
        let updated4KSecs = HashSet<SEC4K_T>()
        let gfs = VhdxWriter.UpdatePBForAllocate str blkcnt_me.zero64 e 0xA00000UL updated4KSecs
        Assert.StrictEqual( 0xA00000UL, gfs )
        Assert.Empty updated4KSecs

    static member m_UpdatePBForAllocate_002_data : obj[][] = [|
        [| BatEntryStatePB.PayloadNotPresent; |];
        [| BatEntryStatePB.PayloadUndefined; |];
        [| BatEntryStatePB.PayloadZero; |];
        [| BatEntryStatePB.PayloadUnapped; |];
    |]

    [<Theory>]
    [<MemberData( "m_UpdatePBForAllocate_002_data" )>]
    member _.UpdatePBForAllocate_002 ( stat : BatEntryStatePB ) =
        let str = VhdxTestFunc.GenStructures 0x100000u 0x100000u 0xA00000UL Blocksize.BS_512 false
        str.BAT.Payloads.[0] <- {
            str.BAT.Payloads.[0] with
                State = stat;
                FileOffset = 0UL;
        }
        use e = [| 0xB00000UL; 0xC00000UL; |] |> Array.toSeq |> _.GetEnumerator()
        let updated4KSecs = HashSet<SEC4K_T>()
        let gfs = VhdxWriter.UpdatePBForAllocate str blkcnt_me.zero64 e 0xA00000UL updated4KSecs
        Assert.StrictEqual( 0xA00000UL, gfs )

        Assert.StrictEqual( BatEntryStatePB.PayloadFullyPresent, str.BAT.Payloads.[0].State )
        Assert.StrictEqual( 0xB00000UL, str.BAT.Payloads.[0].FileOffset )
        Assert.True( e.MoveNext() )
        Assert.StrictEqual( 0xC00000UL, e.Current )
        Assert.StrictEqual( 1, updated4KSecs.Count )
        Assert.True( updated4KSecs.Contains( sec4k_me.ofUInt64 768UL ) )

    [<Theory>]
    [<MemberData( "m_UpdatePBForAllocate_002_data" )>]
    member _.UpdatePBForAllocate_003 ( stat : BatEntryStatePB ) =
        let str = VhdxTestFunc.GenStructures 0x100000u 0x100000u 0xA00000UL Blocksize.BS_512 false
        str.BAT.Payloads.[0] <- {
            str.BAT.Payloads.[0] with
                State = stat;
                FileOffset = 0UL;
        }
        use e = [||] |> Array.toSeq |> _.GetEnumerator()
        let updated4KSecs = HashSet<SEC4K_T>()
        let gfs = VhdxWriter.UpdatePBForAllocate str blkcnt_me.zero64 e 0xA00000UL updated4KSecs
        Assert.StrictEqual( 0xB00000UL, gfs )

        Assert.StrictEqual( BatEntryStatePB.PayloadFullyPresent, str.BAT.Payloads.[0].State )
        Assert.StrictEqual( 0xA00000UL, str.BAT.Payloads.[0].FileOffset )
        Assert.False( e.MoveNext() )
        Assert.StrictEqual( 1, updated4KSecs.Count )
        Assert.True( updated4KSecs.Contains( sec4k_me.ofUInt64 768UL ) )

    [<Fact>]
    member _.UpdatePBForAllocate_004 () =
        let str = VhdxTestFunc.GenStructures 0x100000u 0x100000u 0xA00000UL Blocksize.BS_512 true
        str.BAT.Payloads.[0] <- {
            str.BAT.Payloads.[0] with
                State = BatEntryStatePB.PayloadNotPresent;
                FileOffset = 0UL;
        }
        use e = [||] |> Array.toSeq |> _.GetEnumerator()
        let updated4KSecs = HashSet<SEC4K_T>()
        let gfs = VhdxWriter.UpdatePBForAllocate str blkcnt_me.zero64 e 0xA00000UL updated4KSecs
        Assert.StrictEqual( 0xB00000UL, gfs )

        Assert.StrictEqual( BatEntryStatePB.PayloadPartiallyPresent, str.BAT.Payloads.[0].State )
        Assert.StrictEqual( 0xA00000UL, str.BAT.Payloads.[0].FileOffset )
        Assert.False( e.MoveNext() )
        Assert.StrictEqual( 1, updated4KSecs.Count )
        Assert.True( updated4KSecs.Contains( sec4k_me.ofUInt64 768UL ) )

    [<Fact>]
    member _.UpdatePBForAllocate_005 () =
        let str = VhdxTestFunc.GenStructures 0x100000u 0x4000000u 0x400000000000UL Blocksize.BS_512 false
        str.BAT.Payloads.[1048575] <- {
            str.BAT.Payloads.[1048575] with
                State = BatEntryStatePB.PayloadNotPresent;
                FileOffset = 0UL;
                BatEntryIndex = 999UL
        }
        use e = [| 0xA00000UL |] |> Array.toSeq |> _.GetEnumerator()
        let updated4KSecs = HashSet<SEC4K_T>()
        let gfs = VhdxWriter.UpdatePBForAllocate str ( blkcnt_me.ofUInt64 0x1FFFFFFFFFUL ) e 0x400000000000UL updated4KSecs
        Assert.StrictEqual( 0x400000000000UL, gfs )

        Assert.StrictEqual( BatEntryStatePB.PayloadFullyPresent, str.BAT.Payloads.[1048575].State )
        Assert.StrictEqual( 0xA00000UL, str.BAT.Payloads.[1048575].FileOffset )
        Assert.StrictEqual( 1, updated4KSecs.Count )
        Assert.True( updated4KSecs.Contains( sec4k_me.ofUInt64 769UL ) )

    [<Theory>]
    [<InlineData( 0x2000000000UL,       0x400000000000UL, 512 )>]
    [<InlineData( 0xFFFFFFFFFFFFFFFFUL, 0x400000000000UL, 512 )>]
    [<InlineData( 0x8000UL,             0x1000000UL,      512 )>]
    [<InlineData( 0x400000000UL,        0x400000000000UL, 4096 )>]
    [<InlineData( 0x1000UL,             0x1000000UL,      4096 )>]
    member _.UpdatePBForAllocate_Fail_001 ( lba : uint64 ) ( vds : uint64 ) ( argbs : int ) =
        let bs = if argbs = 512 then Blocksize.BS_512 else Blocksize.BS_4096
        let str = VhdxTestFunc.GenStructures 0x100000u 0x4000000u vds bs false
        use e = [||] |> Array.toSeq |> _.GetEnumerator()
        let updated4KSecs = HashSet<SEC4K_T>()
        let r =
            Assert.Throws<VhdxMediaException>( fun () ->
                VhdxWriter.UpdatePBForAllocate str ( blkcnt_me.ofUInt64 lba ) e vds updated4KSecs |> ignore
            )
        Assert.StartsWith( "Unexpected access range", r.Message )

    [<Theory>]
    [<InlineData( 0x2000000000UL,       0x01UL,               0x400000000000UL, 512 )>]
    [<InlineData( 0x00UL,               0x2000000001UL,       0x400000000000UL, 512 )>]
    [<InlineData( 0xFFFFFFFFFFFFFFFFUL, 0x00UL,               0x400000000000UL, 512 )>]
    [<InlineData( 0xFFFFFFFFFFFFFFFFUL, 0xFFUL,               0x400000000000UL, 512 )>]
    [<InlineData( 0xFFFFFFFFFFFFFFFFUL, 0xFFFFFFFFFFFFFFFFUL, 0x400000000000UL, 512 )>]
    [<InlineData( 0x00UL,               0xFFFFFFFFFFFFFFFFUL, 0x400000000000UL, 512 )>]
    [<InlineData( 0x400000000UL,        0x01UL,               0x400000000000UL, 4096 )>]
    [<InlineData( 0x800UL,              0x801UL,               0x1000000UL,      4096 )>]
    member _.AllocatePayloadBlock_Fail_001 ( lba : uint64 ) ( cnt : uint64 ) ( vds : uint64 ) ( argbs : int ) =
        let bs = if argbs = 512 then Blocksize.BS_512 else Blocksize.BS_4096
        let str = VhdxTestFunc.GenStructures 0x100000u 0x4000000u vds bs false
        let r =
            Assert.Throws<VhdxMediaException>( fun () ->
                VhdxWriter.AllocatePayloadBlock str str.LastFileSize_AtLoaded ( blkcnt_me.ofUInt64 lba ) ( blkcnt_me.ofUInt64 cnt ) |> ignore
            )
        Assert.StartsWith( "Unexpected access range", r.Message )

    [<Fact>]
    member _.AllocatePayloadBlock_Fail_002 () =
        let str = VhdxTestFunc.GenStructures 0x100000u 0x100000u 0xA00000UL Blocksize.BS_512 false
        let str2 = { str with VDI.PayloadBlockSize = 0u; }
        let r =
            Assert.Throws<VhdxMediaException>( fun () ->
                VhdxWriter.AllocatePayloadBlock str2 str2.LastFileSize_AtLoaded blkcnt_me.zero64 blkcnt_me.one64 |> ignore
            )
        Assert.StartsWith( "Unexpected the payload block size value", r.Message )

    [<Fact>]
    member _.AllocatePayloadBlock_Fail_003 () =
        let str = VhdxTestFunc.GenStructures 0x100000u 0x100000u 0xA00000UL Blocksize.BS_512 false
        let r =
            Assert.Throws<VhdxMediaException>( fun () ->
                VhdxWriter.AllocatePayloadBlock str 0UL blkcnt_me.zero64 blkcnt_me.one64 |> ignore
            )
        Assert.StartsWith( "File size too small", r.Message )

    // When the number of logical blocks to be allocated is 0
    [<Theory>]
    [<InlineData( 0x2000000000UL,       0x400000000000UL, 512 )>]
    [<InlineData( 0x400000000UL,        0x400000000000UL, 4096 )>]
    [<InlineData( 0x00UL,               0x1000000UL,      4096 )>]
    member _.AllocatePayloadBlock_002 ( lba : uint64 ) ( vds : uint64 ) ( argbs : int ) =
        let bs = if argbs = 512 then Blocksize.BS_512 else Blocksize.BS_4096
        let str = VhdxTestFunc.GenStructures 0x100000u 0x4000000u vds bs false
        let struct( h, g ) = VhdxWriter.AllocatePayloadBlock str str.LastFileSize_AtLoaded ( blkcnt_me.ofUInt64 lba ) blkcnt_me.zero64
        Assert.Empty h
        Assert.StrictEqual( str.LastFileSize_AtLoaded, g )

    // Only one BAT entry is subject to update.
    [<Theory>]
    [<InlineData( 0UL,       1UL,    0UL, 0 )>]     // head
    [<InlineData( 1UL,       1UL,    0UL, 0 )>]     // 1
    [<InlineData( 2048UL,    1UL,    0UL, 1 )>]     // The beginning of the second BAT entry
    [<InlineData( 1048576UL, 1UL,    1UL, 512 )>]   // The BAT entry located in the second 4K sector is updated.
    [<InlineData( 2097151UL, 1UL,    1UL, 1023 )>]  // end
    [<InlineData( 0UL,       2048UL, 0UL, 0 )>]     // The entire initial payload block
    [<InlineData( 2095104UL, 2048UL, 1UL, 1023 )>]  // The entire payload block at the end
    member _.AllocatePayloadBlock_003 ( lba : uint64 ) ( cnt : uint64 ) ( sec4k : uint64 ) ( bati : int ) =
        let str = VhdxTestFunc.GenStructures 0x100000u 0x100000u 0x40000000UL Blocksize.BS_512 false
        let freeSpace = str.BAT.Payloads.[ bati ].FileOffset
        str.BAT.Payloads.[ bati ] <- {
            str.BAT.Payloads.[ bati ] with
                State = BatEntryStatePB.PayloadNotPresent;
                FileOffset = 0UL;
        }
        let struct( d, r ) =
            VhdxWriter.AllocatePayloadBlock str str.LastFileSize_AtLoaded ( blkcnt_me.ofUInt64 lba ) ( blkcnt_me.ofUInt64 cnt )
        let bat4ksec = ( str.BAT.BATRegionOffset / 4096UL + sec4k )|> sec4k_me.ofUInt64
        Assert.StrictEqual( 1, d.Count )
        Assert.True( d.Contains bat4ksec )
        Assert.StrictEqual( str.LastFileSize_AtLoaded, r )
        Assert.StrictEqual( BatEntryStatePB.PayloadFullyPresent, str.BAT.Payloads.[ bati ].State )
        Assert.StrictEqual( freeSpace, str.BAT.Payloads.[ bati ].FileOffset )

    // Allocate two consecutive logical blocks that span two payload blocks.
    [<Theory>]
    [<InlineData( 2047UL, 0, 1, 1 )>]           // Two BAT entries reside within the same 4K sector.
    [<InlineData( 0xFFFFFUL, 511, 512, 2 )>]    // Two BAT entries reside within different 4K sectors.
    member _.AllocatePayloadBlock_004 ( lba : uint64 ) ( bat0 : int ) ( bat1 : int ) ( sec4kcnt : int ) =
        let str = VhdxTestFunc.GenStructures 0x100000u 0x100000u 0x40000000UL Blocksize.BS_512 false
        let freeSpace0 = str.BAT.Payloads.[ bat0 ].FileOffset
        let freeSpace1 = str.BAT.Payloads.[ bat1 ].FileOffset
        str.BAT.Payloads.[ bat0 ] <- {
            str.BAT.Payloads.[ bat0 ] with
                State = BatEntryStatePB.PayloadNotPresent;
                FileOffset = 0UL;
        }
        str.BAT.Payloads.[ bat1 ] <- {
            str.BAT.Payloads.[ bat1 ] with
                State = BatEntryStatePB.PayloadNotPresent;
                FileOffset = 0UL;
        }
        let struct( d, r ) =
            VhdxWriter.AllocatePayloadBlock str str.LastFileSize_AtLoaded ( blkcnt_me.ofUInt64 lba ) ( blkcnt_me.ofUInt64 2UL )
        let bat4ksec = ( str.BAT.BATRegionOffset / 4096UL )|> sec4k_me.ofUInt64
        Assert.StrictEqual( sec4kcnt, d.Count )
        Assert.True( d.Contains bat4ksec )
        if sec4kcnt = 2 then Assert.True( d.Contains ( bat4ksec + ( sec4k_me.ofUInt64 1UL ) ) )
        Assert.StrictEqual( str.LastFileSize_AtLoaded, r )
        Assert.StrictEqual( BatEntryStatePB.PayloadFullyPresent, str.BAT.Payloads.[ bat0 ].State )
        Assert.StrictEqual( freeSpace0, str.BAT.Payloads.[ bat0 ].FileOffset )
        Assert.StrictEqual( BatEntryStatePB.PayloadFullyPresent, str.BAT.Payloads.[ bat1 ].State )
        Assert.StrictEqual( freeSpace1, str.BAT.Payloads.[ bat1 ].FileOffset )

    // Allocate the entire disk as new
    [<Fact>]
    member _.AllocatePayloadBlock_005 () =
        let str = VhdxTestFunc.GenStructures 0x100000u 0x100000u 0x40000000UL Blocksize.BS_512 false
        let freeSpace = str.BAT.Payloads |> Array.map _.FileOffset
        Array.iteri ( fun idx itr ->
            str.BAT.Payloads.[ idx ] <- {
                str.BAT.Payloads.[ idx ] with
                    State = BatEntryStatePB.PayloadNotPresent;
                    FileOffset = 0UL;
            }
        ) str.BAT.Payloads

        let struct( d, r ) =
            VhdxWriter.AllocatePayloadBlock str str.LastFileSize_AtLoaded blkcnt_me.zero64 ( blkcnt_me.ofUInt64 0x200000UL )
        let bat4ksec = ( str.BAT.BATRegionOffset / 4096UL )|> sec4k_me.ofUInt64
        Assert.StrictEqual( 2, d.Count )
        Assert.True( d.Contains bat4ksec )
        Assert.True( d.Contains ( bat4ksec + ( sec4k_me.ofUInt64 1UL ) ) )
        Assert.StrictEqual( str.LastFileSize_AtLoaded, r )
        Array.iteri ( fun idx itr ->
            Assert.StrictEqual( BatEntryStatePB.PayloadFullyPresent, itr.State )
            Assert.StrictEqual( freeSpace.[idx], itr.FileOffset )
        ) str.BAT.Payloads

    // A parent disk exists.
    [<Fact>]
    member _.AllocatePayloadBlock_006 () =
        let str = VhdxTestFunc.GenStructures 0x100000u 0x100000u 0x40000000UL Blocksize.BS_512 true
        let freeSpace = str.BAT.Payloads.[0].FileOffset
        str.BAT.Payloads.[0] <- {
            str.BAT.Payloads.[0] with
                State = BatEntryStatePB.PayloadNotPresent;
                FileOffset = 0UL;
        }
        let struct( d, r ) =
            VhdxWriter.AllocatePayloadBlock str str.LastFileSize_AtLoaded blkcnt_me.zero64 blkcnt_me.one64
        let bat4ksec = ( str.BAT.BATRegionOffset / 4096UL )|> sec4k_me.ofUInt64
        Assert.StrictEqual( 1, d.Count )
        Assert.True( d.Contains bat4ksec )
        Assert.StrictEqual( str.LastFileSize_AtLoaded, r )
        Assert.StrictEqual( BatEntryStatePB.PayloadPartiallyPresent, str.BAT.Payloads.[0].State )
        Assert.StrictEqual( freeSpace, str.BAT.Payloads.[0].FileOffset )

    // Scenarios in which a file is extended
    [<Fact>]
    member _.AllocatePayloadBlock_007 () =
        let str = VhdxTestFunc.GenStructures 0x100000u 0x100000u 0x40000000UL Blocksize.BS_512 false
        let freeSpace = str.BAT.Payloads.[1023].FileOffset
        let str2 = {
            str with
                LastFileSize_AtLoaded = freeSpace;
        }
        str2.BAT.Payloads.[1023] <- {
            str2.BAT.Payloads.[1023] with
                State = BatEntryStatePB.PayloadNotPresent;
                FileOffset = 0UL;
        }
        let struct( d, r ) =
            VhdxWriter.AllocatePayloadBlock str2 str2.LastFileSize_AtLoaded ( blkcnt_me.ofUInt64 2095104UL ) blkcnt_me.one64
        Assert.StrictEqual( str2.LastFileSize_AtLoaded + uint64 str2.VDI.PayloadBlockSize, r )
        Assert.StrictEqual( BatEntryStatePB.PayloadFullyPresent, str2.BAT.Payloads.[1023].State )
        Assert.StrictEqual( freeSpace, str2.BAT.Payloads.[1023].FileOffset )

    // Cases that have already been assigned
    [<Fact>]
    member _.AllocatePayloadBlock_008 () =
        let str = VhdxTestFunc.GenStructures 0x100000u 0x100000u 0xA00000UL Blocksize.BS_512 false
        let struct( d, r ) =
            VhdxWriter.AllocatePayloadBlock str str.LastFileSize_AtLoaded blkcnt_me.zero64 blkcnt_me.one64
        Assert.StrictEqual( str.LastFileSize_AtLoaded, r )
        Assert.Empty d
        Assert.StrictEqual( BatEntryStatePB.PayloadFullyPresent, str.BAT.Payloads.[0].State )

    [<Theory>]
    [<InlineData( 0x2000000000UL,       0x400000000000UL, 512 )>]
    [<InlineData( 0xFFFFFFFFFFFFFFFFUL, 0x400000000000UL, 512 )>]
    [<InlineData( 0x8000UL,             0x1000000UL,      512 )>]
    [<InlineData( 0x400000000UL,        0x400000000000UL, 4096 )>]
    [<InlineData( 0x1000UL,             0x1000000UL,      4096 )>]
    member _.UpdateSBForAllocate_Fail_001 ( lba : uint64 ) ( vds : uint64 ) ( argbs : int ) =
        let bs = if argbs = 512 then Blocksize.BS_512 else Blocksize.BS_4096
        let str = VhdxTestFunc.GenStructures 0x100000u 0x4000000u vds bs true
        let r =
            Assert.Throws<VhdxMediaException>( fun () ->
                let h = HashSet<SEC4K_T>()
                let d = Dictionary< SEC4K_T, ArraySegment<byte> >()
                VhdxWriter.UpdateSBForAllocate str ( blkcnt_me.ofUInt64 lba ) h d |> ignore
            )
        Assert.StartsWith( "Unexpected access range", r.Message )

    [<Fact>]
    member _.UpdateSBForAllocate_Fail_002 () =
        let str = VhdxTestFunc.GenStructures 0x100000u 0x100000u 0x100000UL Blocksize.BS_512 false
        let r =
            Assert.Throws<VhdxMediaException>( fun () ->
                let d = Dictionary< SEC4K_T, ArraySegment<byte> >()
                VhdxWriter.UpdateSBForAllocate str blkcnt_me.zero64 ( HashSet<SEC4K_T>() ) d |> ignore
            )
        Assert.StartsWith( "The sector bitmap cannot be updated unless it is a differencing VHDX file", r.Message )

    [<Fact>]
    member _.UpdateSBForAllocate_Fail_003 () =
        let str = VhdxTestFunc.GenStructures 0x100000u 0x100000u 0x1000000UL Blocksize.BS_512 true
        let str2 = { str with BAT.SectorBitmap = [||] }
        let r =
            Assert.Throws<VhdxMediaException>( fun () ->
                let d = Dictionary< SEC4K_T, ArraySegment<byte> >()
                VhdxWriter.UpdateSBForAllocate str2 blkcnt_me.zero64 ( HashSet<SEC4K_T>() ) d |> ignore
            )
        Assert.StartsWith( "An unexpected lack of sector bitmaps has occurred", r.Message )

    [<Fact>]
    member _.UpdateSBForAllocate_Fail_004 () =
        let str = VhdxTestFunc.GenStructures 0x100000u 0x100000u 0x1000000UL Blocksize.BS_512 true
        str.BAT.SectorBitmap.[0] <- {
            str.BAT.SectorBitmap.[0] with
                SBState = BatEntryStateSB.SectorBitmapNotPresent;
        }
        let r =
            Assert.Throws<VhdxMediaException>( fun () ->
                let d = Dictionary< SEC4K_T, ArraySegment<byte> >()
                VhdxWriter.UpdateSBForAllocate str blkcnt_me.zero64 ( HashSet<SEC4K_T>() ) d |> ignore
            )
        Assert.StartsWith( "Invalid sector bitmap allocation", r.Message )

    [<Fact>]
    member _.UpdateSBForAllocate_Fail_005 () =
        let str = VhdxTestFunc.GenStructures 0x100000u 0x100000u 0x1000000UL Blocksize.BS_512 true
        str.BAT.SectorBitmap.[0] <- {
            str.BAT.SectorBitmap.[0] with
                Bitmap = Array.zeroCreate<byte> 0xFFFFF
        }
        let r =
            Assert.Throws<VhdxMediaException>( fun () ->
                let d = Dictionary< SEC4K_T, ArraySegment<byte> >()
                VhdxWriter.UpdateSBForAllocate str blkcnt_me.zero64 ( HashSet<SEC4K_T>() ) d |> ignore
            )
        Assert.StartsWith( "Invalid sector bitmap allocation", r.Message )

    [<Theory>]
    [<InlineData( 0x00UL, 0x400000UL, 512 )>]
    member _.UpdateSBForAllocate_001 ( lba : uint64 ) ( vds : uint64 ) ( argbs : int ) =
        let bs = if argbs = 512 then Blocksize.BS_512 else Blocksize.BS_4096
        let str = VhdxTestFunc.GenStructures 0x100000u 0x4000000u vds bs true
        str.BAT.SectorBitmap |> Array.iteri ( fun idx itr ->
            str.BAT.SectorBitmap.[idx] <- {
                itr with
                    Bitmap = Array.init 0x100000 ( fun _ -> 0xFFuy )
            }
        )
        let h = HashSet<SEC4K_T>()
        let d = Dictionary< SEC4K_T, ArraySegment<byte> >()
        let b = VhdxWriter.UpdateSBForAllocate str ( blkcnt_me.ofUInt64 lba ) h d
        Assert.Empty h
        Assert.Empty d
        Assert.False b

    [<Theory>]
    [<InlineData( 0x00UL,     0, 0UL,   0,       0,       0x01uy )>]
    [<InlineData( 0x7FFFUL,   0, 0UL,   0,       4095,    0x80uy )>]
    [<InlineData( 0x8000UL,   0, 1UL,   4096,    4096,    0x01uy )>]
    [<InlineData( 0xFFFFUL,   0, 1UL,   4096,    8191,    0x80uy )>]
    [<InlineData( 0x7FFFFFUL, 0, 255UL, 0xFF000, 0xFFFFF, 0x80uy )>]
    [<InlineData( 0x800000UL, 1, 0UL,   0,       0,       0x01uy )>]
    [<InlineData( 0xFFFFFFUL, 1, 255UL, 0xFF000, 0xFFFFF, 0x80uy )>]
    member _.UpdateSBForAllocate_002 ( lba : uint64 ) ( sbidx : int ) ( sec : uint64 ) ( off : int ) ( bidx : int ) ( expb : byte ) =
        let str = VhdxTestFunc.GenStructures 0x100000u 0x100000u 0x200000000UL Blocksize.BS_512 true

        let h = HashSet<SEC4K_T>()
        let d = Dictionary< SEC4K_T, ArraySegment<byte> >()
        let b = VhdxWriter.UpdateSBForAllocate str ( blkcnt_me.ofUInt64 lba ) h d

        Assert.Empty h
        Assert.StrictEqual( 1, d.Count )
        let bmp4k = sec4k_me.ofUInt64 ( str.BAT.SectorBitmap.[sbidx].FileOffset / 4096UL + sec )
        Assert.StrictEqual( off, d.[ bmp4k ].Offset )
        Assert.StrictEqual( 4096, d.[ bmp4k ].Count )
        Assert.True( Functions.IsSame d.[ bmp4k ].Array str.BAT.SectorBitmap.[sbidx].Bitmap )
        Assert.StrictEqual( expb, str.BAT.SectorBitmap.[sbidx].Bitmap.[bidx] )
        Assert.True b

    [<Theory>]
    [<InlineData( 0x00UL,     0, 0UL,   0,       0,       0x01uy )>]
    [<InlineData( 0xFFFFFFUL, 1, 255UL, 0xFF000, 0xFFFFF, 0x80uy )>]
    member _.UpdateSBForAllocate_003 ( lba : uint64 ) ( sbidx : int ) ( sec : uint64 ) ( off : int ) ( bidx : int ) ( expb : byte ) =
        let str = VhdxTestFunc.GenStructures 0x100000u 0x100000u 0x200000000UL Blocksize.BS_512 true
        str.BAT.SectorBitmap.[sbidx].Bitmap.[bidx] <- ~~~ expb

        let h = HashSet<SEC4K_T>()
        let d = Dictionary< SEC4K_T, ArraySegment<byte> >()
        let b = VhdxWriter.UpdateSBForAllocate str ( blkcnt_me.ofUInt64 lba ) h d

        Assert.Empty h
        Assert.StrictEqual( 1, d.Count )
        let bmp4k = sec4k_me.ofUInt64 ( str.BAT.SectorBitmap.[sbidx].FileOffset / 4096UL + sec )
        Assert.StrictEqual( off, d.[ bmp4k ].Offset )
        Assert.StrictEqual( 4096, d.[ bmp4k ].Count )
        Assert.True( Functions.IsSame d.[ bmp4k ].Array str.BAT.SectorBitmap.[sbidx].Bitmap )
        Assert.StrictEqual( 0xFFuy, str.BAT.SectorBitmap.[sbidx].Bitmap.[bidx] )
        Assert.True b

    [<Theory>]
    [<InlineData( 0x00UL,     0, 0,       0x01uy, 0    )>]
    [<InlineData( 0xFFFFFFUL, 1, 0xFFFFF, 0x80uy, 8191 )>]
    member _.UpdateSBForAllocate_004 ( lba : uint64 ) ( sbidx : int ) ( bidx : int ) ( expb : byte ) ( pbidx : int ) =
        let str = VhdxTestFunc.GenStructures 0x100000u 0x100000u 0x200000000UL Blocksize.BS_512 true
        for i = 0 to 1048575 do
            str.BAT.SectorBitmap.[sbidx].Bitmap.[i] <- 0xFFuy
        str.BAT.SectorBitmap.[sbidx].Bitmap.[bidx] <- ~~~ expb
        str.BAT.Payloads.[pbidx] <- {
            str.BAT.Payloads.[pbidx] with
                State = BatEntryStatePB.PayloadPartiallyPresent;
        }

        let h = HashSet<SEC4K_T>()
        let d = Dictionary< SEC4K_T, ArraySegment<byte> >()
        let b = VhdxWriter.UpdateSBForAllocate str ( blkcnt_me.ofUInt64 lba ) h d

        Assert.StrictEqual( 1, h.Count )
        let bat4k = sec4k_me.ofUInt64 ( ( str.BAT.BATRegionOffset + str.BAT.Payloads.[pbidx].BatEntryIndex * 8UL ) / 4096UL )
        Assert.True( h.Contains bat4k )
        Assert.StrictEqual( BatEntryStatePB.PayloadFullyPresent, str.BAT.Payloads.[pbidx].State )
        Assert.True b

    [<Fact>]
    member _.ClearUnreferencedSB_Fail_001() =
        let str = VhdxTestFunc.GenStructures 0x100000u 0x100000u 0x100000UL Blocksize.BS_512 false
        let r = Assert.Throws<VhdxMediaException>( fun _ ->
            VhdxWriter.ClearUnreferencedSB str ( Dictionary< SEC4K_T, ArraySegment<byte> >() )
        )
        Assert.StartsWith( "The sector bitmap cannot be updated unless it is a differencing VHDX file", r.Message )

    [<Fact>]
    member _.ClearUnreferencedSB_Fail_002() =
        let str = VhdxTestFunc.GenStructures 0x100000u 0x100000u 0x100000UL Blocksize.BS_512 true
        let str2 = {
            str with
                BAT.SectorBitmap = [||];
        }
        let r = Assert.Throws<VhdxMediaException>( fun _ ->
            VhdxWriter.ClearUnreferencedSB str2 ( Dictionary< SEC4K_T, ArraySegment<byte> >() )
        )
        Assert.StartsWith( "An unexpected lack of sector bitmaps has occurred", r.Message )

    [<Fact>]
    member _.ClearUnreferencedSB_Fail_003() =
        let str = VhdxTestFunc.GenStructures 0x100000u 0x100000u 0x100000UL Blocksize.BS_512 true
        str.BAT.SectorBitmap.[0] <- {
            str.BAT.SectorBitmap.[0] with
                SBState = BatEntryStateSB.SectorBitmapNotPresent;
        }
        let r = Assert.Throws<VhdxMediaException>( fun _ ->
            VhdxWriter.ClearUnreferencedSB str ( Dictionary< SEC4K_T, ArraySegment<byte> >() )
        )
        Assert.StartsWith( "Invalid sector bitmap allocation", r.Message )

    [<Fact>]
    member _.ClearUnreferencedSB_Fail_004() =
        let str = VhdxTestFunc.GenStructures 0x100000u 0x100000u 0x100000UL Blocksize.BS_512 true
        str.BAT.SectorBitmap.[0] <- {
            str.BAT.SectorBitmap.[0] with
                Bitmap = Array.zeroCreate<byte> 0x200000;
        }
        let r = Assert.Throws<VhdxMediaException>( fun _ ->
            VhdxWriter.ClearUnreferencedSB str ( Dictionary< SEC4K_T, ArraySegment<byte> >() )
        )
        Assert.StartsWith( "Invalid sector bitmap allocation", r.Message )

    [<Fact>]
    member _.ClearUnreferencedSB_Fail_005() =
        let str = VhdxTestFunc.GenStructures 0x100000u 0x1000000u 0x13C000000UL Blocksize.BS_512 true
        let str2 = {
            str with
                VDI.PayloadBlockSize = 0xD00000u;   // 13MB
        }
        for i = 0 to 314 do
            str2.BAT.Payloads.[i] <- {
                str2.BAT.Payloads.[i] with
                    State = BatEntryStatePB.PayloadPartiallyPresent;
            }
        let r = Assert.Throws<VhdxMediaException>( fun _ ->
            VhdxWriter.ClearUnreferencedSB str2 ( Dictionary< SEC4K_T, ArraySegment<byte> >() )
        )
        Assert.StartsWith( "Unexpected sector bitmap length", r.Message )

    static member m_ClearUnreferencedSB_001_data : obj[][] = [|

        [| BatEntryStatePB.PayloadNotPresent;       0x00uy; 0x00uy; false; |]
        [| BatEntryStatePB.PayloadNotPresent;       0xFFuy; 0x00uy; true;  |]
        [| BatEntryStatePB.PayloadUndefined;        0x00uy; 0x00uy; false; |]
        [| BatEntryStatePB.PayloadUndefined;        0xFFuy; 0x00uy; true;  |]
        [| BatEntryStatePB.PayloadZero;             0x00uy; 0xFFuy; true;  |]
        [| BatEntryStatePB.PayloadZero;             0xFFuy; 0xFFuy; false; |]
        [| BatEntryStatePB.PayloadUnapped;          0x00uy; 0x00uy; false; |]
        [| BatEntryStatePB.PayloadUnapped;          0xFFuy; 0x00uy; true;  |]
        [| BatEntryStatePB.PayloadFullyPresent;     0x00uy; 0xFFuy; true;  |]
        [| BatEntryStatePB.PayloadFullyPresent;     0xFFuy; 0xFFuy; false; |]
        [| BatEntryStatePB.PayloadPartiallyPresent; 0x00uy; 0x00uy; false; |]
        [| BatEntryStatePB.PayloadPartiallyPresent; 0xFFuy; 0xFFuy; false; |]
    |]

    [<Theory>]
    [<MemberData( "m_ClearUnreferencedSB_001_data" )>]
    member _.ClearUnreferencedSB_001 ( pbs : BatEntryStatePB ) ( initsb : byte ) ( expsb : byte ) ( upflg : bool ) =
        let str = VhdxTestFunc.GenStructures 0x100000u 0x100000u 0x100000UL Blocksize.BS_512 true
        str.BAT.Payloads.[0] <- {
            str.BAT.Payloads.[0] with
                State = pbs;
        }
        for j = 0 to 255 do
            str.BAT.SectorBitmap.[0].Bitmap.[j] <- initsb

        let d = Dictionary< SEC4K_T, ArraySegment<byte> >()
        VhdxWriter.ClearUnreferencedSB str d

        if upflg then
            Assert.StrictEqual( 1, d.Count )
            let sb4k = str.BAT.SectorBitmap.[0].FileOffset / 4096UL |> sec4k_me.ofUInt64
            Assert.StrictEqual( ArraySegment( str.BAT.SectorBitmap.[0].Bitmap, 0, 4096 ),  d.[ sb4k ] )
        else
            Assert.Empty d

        for j = 0 to 255 do
            Assert.StrictEqual( expsb, str.BAT.SectorBitmap.[0].Bitmap.[j] )

    [<Fact>]
    member _.ClearUnreferencedSB_002() =
        let str = VhdxTestFunc.GenStructures 0x100000u 0x1000000u 0x101000000UL Blocksize.BS_512 true

        Assert.StrictEqual( 257, str.BAT.Payloads.Length )
        for i = 0 to 256 do
            str.BAT.Payloads.[i] <- {
                str.BAT.Payloads.[i] with
                    State =
                        if i < 255 then
                            BatEntryStatePB.PayloadPartiallyPresent
                        else
                            BatEntryStatePB.PayloadFullyPresent;
            }

        let d = Dictionary< SEC4K_T, ArraySegment<byte> >()
        VhdxWriter.ClearUnreferencedSB str d

        Assert.StrictEqual( 2, d.Count )
        let sb4k1 = ( str.BAT.SectorBitmap.[0].FileOffset / 4096UL + 255UL ) |> sec4k_me.ofUInt64
        Assert.StrictEqual( ArraySegment( str.BAT.SectorBitmap.[0].Bitmap, 1044480, 4096 ),  d.[ sb4k1 ] )
        for i = 1044480 to 1044480 + 4095 do
            Assert.StrictEqual( 0xFFuy, str.BAT.SectorBitmap.[0].Bitmap.[i] )
        
        let sb4k2 = ( str.BAT.SectorBitmap.[1].FileOffset / 4096UL ) |> sec4k_me.ofUInt64
        Assert.StrictEqual( ArraySegment( str.BAT.SectorBitmap.[1].Bitmap, 0, 4096 ),  d.[ sb4k2 ] )
        for i = 0 to 4095 do
            Assert.StrictEqual( 0xFFuy, str.BAT.SectorBitmap.[1].Bitmap.[i] )


    [<Theory>]
    [<InlineData( 0x2000000000UL,       0x01UL,               0x400000000000UL, 512 )>]
    [<InlineData( 0x00UL,               0x2000000001UL,       0x400000000000UL, 512 )>]
    [<InlineData( 0xFFFFFFFFFFFFFFFFUL, 0x00UL,               0x400000000000UL, 512 )>]
    [<InlineData( 0xFFFFFFFFFFFFFFFFUL, 0xFFUL,               0x400000000000UL, 512 )>]
    [<InlineData( 0xFFFFFFFFFFFFFFFFUL, 0xFFFFFFFFFFFFFFFFUL, 0x400000000000UL, 512 )>]
    [<InlineData( 0x00UL,               0xFFFFFFFFFFFFFFFFUL, 0x400000000000UL, 512 )>]
    [<InlineData( 0x400000000UL,        0x01UL,               0x400000000000UL, 4096 )>]
    [<InlineData( 0x800UL,              0x801UL,              0x1000000UL,      4096 )>]
    member _.UpdateSectorBitmap_Fail_001 ( lba : uint64 ) ( cnt : uint64 ) ( vds : uint64 ) ( argbs : int ) =
        let bs = if argbs = 512 then Blocksize.BS_512 else Blocksize.BS_4096
        let str = VhdxTestFunc.GenStructures 0x100000u 0x4000000u vds bs false
        let r =
            Assert.Throws<VhdxMediaException>( fun () ->
                VhdxWriter.UpdateSectorBitmap str ( HashSet<SEC4K_T>() ) ( blkcnt_me.ofUInt64 lba ) ( blkcnt_me.ofUInt64 cnt ) |> ignore
            )
        Assert.StartsWith( "Unexpected access range", r.Message )

    [<Theory>]
    [<InlineData( 0x2000000000UL,       0x400000000000UL, 512 )>]
    [<InlineData( 0x00UL,               0x400000000000UL, 512 )>]
    [<InlineData( 0x400000000UL,        0x400000000000UL, 4096 )>]
    member _.UpdateSectorBitmap_001 ( lba : uint64 ) ( vds : uint64 ) ( argbs : int ) =
        let bs = if argbs = 512 then Blocksize.BS_512 else Blocksize.BS_4096
        let str = VhdxTestFunc.GenStructures 0x100000u 0x4000000u vds bs false
        let r = VhdxWriter.UpdateSectorBitmap str ( HashSet<SEC4K_T>() ) ( blkcnt_me.ofUInt64 lba ) blkcnt_me.zero64
        Assert.Empty r

    static member m_UpdateSectorBitmap_002_data : obj[][] = [|
        [|
            0UL; 1;
            [| ( 0UL, 0, 0, 0, [| 0x01uy; 0x00uy; |] ) |];
            0;
        |];
        [|
            0UL; 8;
            [| ( 0UL, 0, 0, 0, [| 0xFFuy; 0x00uy; |] ) |];
            0;
        |];
        [|
            32760UL; 16;
            [| ( 0UL, 0, 0, 4094, [| 0x00uy; 0xFFuy |] ); ( 1UL, 0, 4096, 4096, [| 0xFFuy; 0x00uy; |] ) |];
            0;
        |];
        [|
            8388600UL; 16;
            [| ( 255UL, 0, 1044480, 1048574, [| 0x00uy; 0xFFuy |] ); ( 0UL, 1, 0, 0, [| 0xFFuy; 0x00uy |] ) |];
            0;
        |];
        [|
            0UL; 8388608;
            [|
                for i = 0 to 255 do
                    ( uint64 i, 0, i * 4096, i * 4096, Array.init 4096 ( fun _ -> 0xFFuy ) )
            |];
            8;
        |];
    |]

    [<Theory>]
    [<MemberData( "m_UpdateSectorBitmap_002_data" )>]
    member _.UpdateSectorBitmap_002 ( lba : uint64 ) ( cnt : uint64 ) ( exp : ( uint64 * int * int * int * byte[] )[] ) ( pb4kcnt : int ) =
        let str = VhdxTestFunc.GenStructures 0x100000u 0x100000u 0x200000000UL Blocksize.BS_512 true

        let h = HashSet<SEC4K_T>()
        let d = VhdxWriter.UpdateSectorBitmap str h ( blkcnt_me.ofUInt64 lba ) ( blkcnt_me.ofUInt64 cnt )

        Assert.StrictEqual( pb4kcnt, h.Count )
        Assert.StrictEqual( exp.Length, d.Count )

        for ( sec4k, sbidx, asoff, expidx, expb ) in exp do
            let bmp4k = sec4k_me.ofUInt64 ( str.BAT.SectorBitmap.[sbidx].FileOffset / 4096UL + sec4k )
            Assert.StrictEqual( asoff, d.[ bmp4k ].Offset )
            Assert.StrictEqual( 4096, d.[ bmp4k ].Count )
            Assert.True( Functions.IsSame d.[ bmp4k ].Array str.BAT.SectorBitmap.[sbidx].Bitmap )
            Assert.True(( expb = str.BAT.SectorBitmap.[sbidx].Bitmap.[ expidx .. expidx + expb.Length - 1 ] ))

    [<Fact>]
    member _.UpdateSectorBitmap_003 () =
        let str = VhdxTestFunc.GenStructures 0x100000u 0x100000u 0x200000000UL Blocksize.BS_512 true
        let h = HashSet<SEC4K_T>( [| for i in 0UL .. 9UL do sec4k_me.ofUInt64 i |] )
        let d = VhdxWriter.UpdateSectorBitmap str h blkcnt_me.zero64 blkcnt_me.one64
        Assert.StrictEqual( 10, h.Count )

    [<Fact>]
    member _.UpdateSectorBitmap_004 () =
        let str = VhdxTestFunc.GenStructures 0x100000u 0x100000u 0x200000000UL Blocksize.BS_512 true
        for i = 0 to 1 do
            str.BAT.Payloads.[i] <- {
                str.BAT.Payloads.[i] with
                    State = BatEntryStatePB.PayloadPartiallyPresent;
            }
        for i = 0 to 511 do
            str.BAT.SectorBitmap.[0].Bitmap.[i] <- 0xFFuy;
        str.BAT.SectorBitmap.[0].Bitmap.[255] <- 0x7Fuy;
        str.BAT.SectorBitmap.[0].Bitmap.[256] <- 0xFEuy;

        let h = HashSet<SEC4K_T>()
        let d = VhdxWriter.UpdateSectorBitmap str h ( blkcnt_me.ofUInt64 2047UL ) ( blkcnt_me.ofUInt64 2UL )
        Assert.StrictEqual( 1, h.Count )
        Assert.True( h.Contains ( sec4k_me.ofUInt64 ( str.BAT.BATRegionOffset / 4096UL ) ) )
        for i = 0 to 1 do
            Assert.StrictEqual( BatEntryStatePB.PayloadFullyPresent, str.BAT.Payloads.[i].State )

    static member m_PayloadBlockEntryToBytes_001_data : obj[][] = [|
        [| 0x123456789ABCDEF1UL; BatEntryStatePB.PayloadNotPresent;       [| 0x00uy; 0x00uy; 0xB0uy; 0x9Auy; 0x78uy; 0x56uy; 0x34uy; 0x12uy;|]; |]
        [| 0x123456789ABCDEF1UL; BatEntryStatePB.PayloadUndefined;        [| 0x01uy; 0x00uy; 0xB0uy; 0x9Auy; 0x78uy; 0x56uy; 0x34uy; 0x12uy;|]; |]
        [| 0x123456789ABCDEF1UL; BatEntryStatePB.PayloadZero;             [| 0x02uy; 0x00uy; 0xB0uy; 0x9Auy; 0x78uy; 0x56uy; 0x34uy; 0x12uy;|]; |]
        [| 0x123456789ABCDEF1UL; BatEntryStatePB.PayloadUnapped;          [| 0x03uy; 0x00uy; 0xB0uy; 0x9Auy; 0x78uy; 0x56uy; 0x34uy; 0x12uy;|]; |]
        [| 0x123456789ABCDEF1UL; BatEntryStatePB.PayloadFullyPresent;     [| 0x06uy; 0x00uy; 0xB0uy; 0x9Auy; 0x78uy; 0x56uy; 0x34uy; 0x12uy;|]; |]
        [| 0x123456789ABCDEF1UL; BatEntryStatePB.PayloadPartiallyPresent; [| 0x07uy; 0x00uy; 0xB0uy; 0x9Auy; 0x78uy; 0x56uy; 0x34uy; 0x12uy;|]; |]
    |]

    [<Theory>]
    [<MemberData( "m_PayloadBlockEntryToBytes_001_data" )>]
    member _.PayloadBlockEntryToBytes_001 ( fileOffset : uint64 ) ( state : BatEntryStatePB ) ( exp : byte[] ) =
        let buf = Array.zeroCreate<byte> 8
        let e = {
            BatEntryIndex = 0UL;
            State = state;
            FileOffset = fileOffset;
        }
        VhdxWriter.PayloadBlockEntryToBytes buf 0u e
        Assert.True(( exp = buf ))

    [<Theory>]
    [<InlineData( 0, 0u )>]
    [<InlineData( 8, 1u )>]
    member _.PayloadBlockEntryToBytes_Fail_001 ( buflen : int ) ( offset : uint32 ) =
        let buf = Array.zeroCreate<byte> buflen
        let e = {
            BatEntryIndex = 0UL;
            State = BatEntryStatePB.PayloadPartiallyPresent;
            FileOffset = 0UL;
        }
        Assert.ThrowsAny<Exception> ( fun _ ->
            VhdxWriter.PayloadBlockEntryToBytes buf offset e
        ) |> ignore

    static member m_SectorBitmapEntryToBytes_001_data : obj[][] = [|
        [| 0x123456789ABCDEF1UL; BatEntryStateSB.SectorBitmapNotPresent; [| 0x00uy; 0x00uy; 0xB0uy; 0x9Auy; 0x78uy; 0x56uy; 0x34uy; 0x12uy;|]; |]
        [| 0x123456789ABCDEF1UL; BatEntryStateSB.SectorBitmapPresent;    [| 0x06uy; 0x00uy; 0xB0uy; 0x9Auy; 0x78uy; 0x56uy; 0x34uy; 0x12uy;|]; |]
    |]

    [<Theory>]
    [<MemberData( "m_SectorBitmapEntryToBytes_001_data" )>]
    member _.SectorBitmapEntryToBytes_001 ( fileOffset : uint64 ) ( state : BatEntryStateSB ) ( exp : byte[] ) =
        let buf = Array.zeroCreate<byte> 8
        let e = {
            BatEntryIndex = 0UL;
            SBState = state;
            FileOffset = fileOffset;
            Bitmap = [||];
        }
        VhdxWriter.SectorBitmapEntryToBytes buf 0u e
        Assert.True(( exp = buf ))

    [<Theory>]
    [<InlineData( 0, 0u )>]
    [<InlineData( 8, 1u )>]
    member _.SectorBitmapEntryToBytes_Fail_001 ( buflen : int ) ( offset : uint32 ) =
        let buf = Array.zeroCreate<byte> buflen
        let e = {
            BatEntryIndex = 0UL;
            SBState = BatEntryStateSB.SectorBitmapPresent;
            FileOffset = 0UL;
            Bitmap = [||];
        }
        Assert.ThrowsAny<Exception> ( fun _ ->
            VhdxWriter.SectorBitmapEntryToBytes buf offset e
        ) |> ignore

    [<Fact>]
    member _.CreateBATEntryTableFrom4KSectorNumber_001 () =
        let str = VhdxTestFunc.GenStructures 0x100000u 0x100000u 0x200000000UL Blocksize.BS_512 true
        let bat4k = str.BAT.BATRegionOffset / 4096UL
        let r = Array.zeroCreate<byte> 4096
        VhdxWriter.CreateBATEntryTableFrom4KSectorNumber str.BAT ( sec4k_me.ofUInt64 bat4k ) r
        Assert.StrictEqual( 4096, r.Length )

        let wbuf = Array.zeroCreate<byte> 8
        VhdxWriter.PayloadBlockEntryToBytes wbuf 0u str.BAT.Payloads.[0]
        Assert.True(( r.[ 0 .. 7 ] = wbuf ))

        VhdxWriter.PayloadBlockEntryToBytes wbuf 0u str.BAT.Payloads.[511]
        Assert.True(( r.[ 4088 .. 4095 ] = wbuf ))

    [<Fact>]
    member _.CreateBATEntryTableFrom4KSectorNumber_002 () =
        // Chunk Rate = 16, Payload Block Count = 2048, Sector Bitmap Count = 128
        let str = VhdxTestFunc.GenStructures 0x100000u 0x10000000u 0x8000000000UL Blocksize.BS_512 true
        let bat4k = str.BAT.BATRegionOffset / 4096UL
        let r = Array.zeroCreate<byte> 4096
        VhdxWriter.CreateBATEntryTableFrom4KSectorNumber str.BAT ( sec4k_me.ofUInt64 bat4k ) r
        Assert.StrictEqual( 4096, r.Length )

        let wbuf = Array.zeroCreate<byte> 8
        VhdxWriter.PayloadBlockEntryToBytes wbuf 0u str.BAT.Payloads.[0]
        Assert.True(( r.[ 0 .. 7 ] = wbuf ))

        VhdxWriter.SectorBitmapEntryToBytes wbuf 0u str.BAT.SectorBitmap.[29]
        Assert.True(( r.[ 4072 .. 4079 ] = wbuf ))

        VhdxWriter.PayloadBlockEntryToBytes wbuf 0u str.BAT.Payloads.[481]
        Assert.True(( r.[ 4088 .. 4095 ] = wbuf ))

    [<Fact>]
    member _.CreateBATEntryTableFrom4KSectorNumber_003 () =
        // Chunk Rate = 16, Payload Block Count = 2048, Sector Bitmap Count = 128
        let str = VhdxTestFunc.GenStructures 0x100000u 0x10000000u 0x8000000000UL Blocksize.BS_512 true
        let bat4k = str.BAT.BATRegionOffset / 4096UL
        let r = Array.zeroCreate<byte> 4096
        VhdxWriter.CreateBATEntryTableFrom4KSectorNumber str.BAT ( sec4k_me.ofUInt64 ( bat4k + 4UL ) ) r
        Assert.StrictEqual( 4096, r.Length )

        let wbuf = Array.zeroCreate<byte> 8
        VhdxWriter.PayloadBlockEntryToBytes wbuf 0u str.BAT.Payloads.[1928]
        Assert.True(( r.[ 0 .. 7 ] = wbuf ))

        VhdxWriter.SectorBitmapEntryToBytes wbuf 0u str.BAT.SectorBitmap.[126]
        Assert.True(( r.[ 880 .. 887 ] = wbuf ))

        VhdxWriter.PayloadBlockEntryToBytes wbuf 0u str.BAT.Payloads.[2047]
        Assert.True(( r.[ 1008 .. 1015 ] = wbuf ))

        Array.fill wbuf 0 8 0uy
        Assert.True(( r.[ 1016 .. 1023 ] = wbuf ))
        Assert.True(( r.[ 4088 .. 4095 ] = wbuf ))

    [<Fact>]
    member _.CreateBATEntryTableFrom4KSectorNumber_004 () =
        let str = VhdxTestFunc.GenStructures 0x100000u 0x100000u 0x100000UL Blocksize.BS_512 true
        let bat4k = str.BAT.BATRegionOffset / 4096UL
        let bat4kcnt = str.BAT.BATRegionLength / 4096u |> uint64
        let r = Array.zeroCreate<byte> 4096
        VhdxWriter.CreateBATEntryTableFrom4KSectorNumber str.BAT ( sec4k_me.ofUInt64 ( bat4k + bat4kcnt - 1UL ) ) r
        Assert.StrictEqual( 4096, r.Length )

    [<Theory>]
    [<InlineData( 0xFFFFFFFFFFFFFFFFUL )>]  // -1
    [<InlineData( 256UL )>]
    member _.CreateBATEntryTableFrom4KSectorNumber_Fail_001 ( a : uint64 ) =
        let str = VhdxTestFunc.GenStructures 0x100000u 0x100000u 0x100000UL Blocksize.BS_512 true
        let bat4k = str.BAT.BATRegionOffset / 4096UL
        let r =
            Assert.Throws<VhdxMediaException>( fun () ->
                let r = Array.zeroCreate<byte> 4096
                VhdxWriter.CreateBATEntryTableFrom4KSectorNumber str.BAT ( sec4k_me.ofUInt64 ( bat4k + a ) ) r
            )
        Assert.StartsWith( "Out of range 4K sector number", r.Message )

    [<Theory>]
    [<InlineData( 0 )>]
    [<InlineData( 4095 )>]
    member _.CreateBATEntryTableFrom4KSectorNumber_Fail_002 ( len : int ) =
        let str = VhdxTestFunc.GenStructures 0x100000u 0x100000u 0x100000UL Blocksize.BS_512 true
        let bat4k = str.BAT.BATRegionOffset / 4096UL
        let r =
            Assert.Throws<VhdxMediaException>( fun () ->
                let r = Array.zeroCreate<byte> len
                VhdxWriter.CreateBATEntryTableFrom4KSectorNumber str.BAT ( sec4k_me.ofUInt64 bat4k ) r
            )
        Assert.StartsWith( "The buffer length is insufficient. It must be at least 4096 bytes", r.Message )

    [<Fact>]
    member _.WriteUpdatedBAT_001 () =
        task {
            let fname = Path.GetTempFileName()
            let fa = FileAccessor( fname, 1u, false )
            let str = VhdxTestFunc.GenStructures 0x100000u 0x100000u 0x200000UL Blocksize.BS_512 true
            do! fa.SetFileSize 0x500000UL
            let! r = VhdxWriter.WriteUpdatedBAT fa str str.LoadedVarHeader [||] 0x500000UL
            Assert.StrictEqual(( str.LoadedVarHeader, r ))
            GlbFunc.DeleteFile fname
        }

    [<Fact>]
    member _.WriteUpdatedBAT_Fail_001 () =
        task {
            let fa = FileAccessor( "a", 1u, false, ( fun _ _ _ _ -> new Stream_Stub( p_get_Length = ( fun _ -> 0L ) ) ), ( fun _ -> true ) )
            let str = VhdxTestFunc.GenStructures 0x100000u 0x100000u 0x200000UL Blocksize.BS_512 true
            let str2 = { str with ImmHeader.LogLength = 0u }
            let! r =
                Assert.ThrowsAsync<VhdxMediaException>( fun () -> task {
                    let! _ = VhdxWriter.WriteUpdatedBAT fa str2 str.LoadedVarHeader [||] 0x500000UL
                    ()
                } )
            Assert.StartsWith( "Unexpected log area size", r.Message )
        }

    [<Fact>]
    member _.WriteUpdatedBAT_Fail_002 () =
        task {
            let fname = Path.GetTempFileName()
            let fa = FileAccessor( fname, 1u, true )
            let str = VhdxTestFunc.GenStructures 0x100000u 0x100000u 0x200000UL Blocksize.BS_512 true
            let bat4k = str.BAT.BATRegionOffset / 4096UL |> sec4k_me.ofUInt64
            let! r =
                Assert.ThrowsAsync<InvalidOperationException>( fun () -> task {
                    let! _ = VhdxWriter.WriteUpdatedBAT fa str str.LoadedVarHeader [| bat4k |] 0x500000UL
                    ()
                } )
            Assert.StartsWith( "File opened read-only", r.Message )
            GlbFunc.DeleteFile fname
        }

    [<Fact>]
    member _.WriteUpdatedBAT_002 () =
        task {
            // Create temp VHDX file
            let fname = Path.GetTempFileName()
            let fa1 = FileAccessor( fname, 1u, false )
            do! VhdxCreator.Create None fa1 0x100000u 0x100000u true 0x200000UL Blocksize.BS_512
            let! str = VhdxReader.ReadVhdx fa1
            fa1.Close()

            // Open the VHDX file in a way that causes the second header update to fail.
            let mutable cnt = 0
            let fc ( fn : string ) ( fm : FileMode ) ( fa : FileAccess ) ( fs : FileShare ) : Stream =
                let tmpfile = File.Open( fname, FileMode.Open, FileAccess.ReadWrite, FileShare.None )
                new Stream_Stub(
                    p_get_Length = ( fun () -> tmpfile.Length ),
                    p_SetLength = ( fun s -> tmpfile.SetLength s ),
                    p_Seek = ( fun ( s, o ) ->
                        if s = 0x10000L || s = 0x20000L then
                            cnt <- cnt + 1
                            if cnt = 3 then raise <| Exception( "xxx" )
                        tmpfile.Seek( s, o )
                    ),
                    p_WriteAsync = tmpfile.WriteAsync,
                    p_ReadAsync = tmpfile.ReadAsync,
                    p_FlushAsync = tmpfile.FlushAsync,
                    p_Close = tmpfile.Close
                )
            let fa2 = FileAccessor( fname, 1u, false, fc, fun _ -> true )
            let bat4k = str.BAT.BATRegionOffset / 4096UL |> sec4k_me.ofUInt64

            let! r =
                Assert.ThrowsAsync<Exception> ( fun () -> task {
                    let! _ = VhdxWriter.WriteUpdatedBAT fa2 str str.LoadedVarHeader [| bat4k |] str.LastFileSize_AtLoaded
                    ()
                })
            Assert.StrictEqual( "xxx", r.Message )

            let expbat = Array.zeroCreate<byte> 4096
            VhdxWriter.CreateBATEntryTableFrom4KSectorNumber str.BAT bat4k expbat

            let! str2 = VhdxReader.ReadVhdx fa2
            Assert.StrictEqual( 1, str2.Log.Length )
            Assert.StrictEqual( 1u, str2.Log.[0].DescriptorCount )
            match str2.Log.[0].Descriptors.[0] with
            | LogDescriptor.Data( dd ) ->
                Assert.StrictEqual( str.BAT.BATRegionOffset, dd.FileOffset )
                Assert.True(( dd.LeadingBytes = expbat.[ 0 .. 7 ] ))
                Assert.True(( dd.TrailingBytes = expbat.[ 4092 .. ] ))
            | _ ->
                Assert.Fail __LINE__

            fa2.Close()
            GlbFunc.DeleteFile fname
        }

    [<Theory>]
    [<InlineData( -1, 4 )>]
    [<InlineData( 0, 4 )>]
    [<InlineData( 1, 8 )>]
    member _.WriteUpdatedBAT_003 ( sd : int ) ( exp : int ) =
        task {
            let fname = Path.GetTempFileName()
            let fa1 = FileAccessor( fname, 1u, false )
            do! VhdxCreator.Create None fa1 0x100000u 0x100000u true 0x200000UL Blocksize.BS_512
            let! str = VhdxReader.ReadVhdx fa1
            fa1.Close()

            let mutable cnt = 0
            let fc ( fn : string ) ( fm : FileMode ) ( fa : FileAccess ) ( fs : FileShare ) : Stream =
                let tmpfile = File.Open( fname, FileMode.Open, FileAccess.ReadWrite, FileShare.None )
                new Stream_Stub(
                    p_get_Length = ( fun () -> tmpfile.Length ),
                    p_SetLength = ( fun s -> tmpfile.SetLength s ),
                    p_Seek = ( fun ( s, o ) ->
                        // Count the number of times the header is written
                        if s = 0x10000L || s = 0x20000L then
                            cnt <- cnt + 1
                        tmpfile.Seek( s, o )
                    ),
                    p_WriteAsync = tmpfile.WriteAsync,
                    p_ReadAsync = tmpfile.ReadAsync,
                    p_FlushAsync = tmpfile.FlushAsync,
                    p_Close = tmpfile.Close
                )
            let fa2 = FileAccessor( fname, 1u, false, fc, fun _ -> true )
            let bat4k = str.BAT.BATRegionOffset / 4096UL |> sec4k_me.ofUInt64

            let wseccnt = VhdxCorrupter.Max4KSectorCountFromLogCapacity 0x100000u |> int
            let vsec = Array.init ( wseccnt + sd ) ( fun _ -> bat4k )
            let! r = VhdxWriter.WriteUpdatedBAT fa2 str str.LoadedVarHeader vsec str.LastFileSize_AtLoaded
            Assert.StrictEqual( exp, cnt )
            Assert.StrictEqual( Guid(), r.LogGuid )
            Assert.StrictEqual( str.LoadedVarHeader.SequenceNumber + uint64 exp, r.SequenceNumber )

            fa2.Close()
            GlbFunc.DeleteFile fname
        }

    [<Fact>]
    member _.WriteUpdatedBAT_004 () =
        task {
            let fname = Path.GetTempFileName()
            let fa1 = FileAccessor( fname, 1u, false )
            do! VhdxCreator.Create None fa1 0x100000u 0x100000u true 0x200000UL Blocksize.BS_512
            let! str = VhdxReader.ReadVhdx fa1
            let bat4k = str.BAT.BATRegionOffset / 4096UL |> sec4k_me.ofUInt64

            str.BAT.Payloads.[0] <- {
                str.BAT.Payloads.[0] with
                    State = BatEntryStatePB.PayloadUndefined;
            }
            let! r = VhdxWriter.WriteUpdatedBAT fa1 str str.LoadedVarHeader [| bat4k |] str.LastFileSize_AtLoaded
            Assert.StrictEqual( Guid(), r.LogGuid )

            let! str2 = VhdxReader.ReadVhdx fa1
            Assert.Empty str2.Log
            Assert.StrictEqual( BatEntryStatePB.PayloadUndefined, str2.BAT.Payloads.[0].State )
            Assert.StrictEqual( str.LastFileSize_AtLoaded, fa1.FileSize )

            fa1.Close()
            GlbFunc.DeleteFile fname
        }

    [<Theory>]
    [<InlineData( 0x800000UL, 0xA00000UL )>]
    [<InlineData( 0xA00000UL, 0x800000UL )>]
    member _.WriteUpdatedBAT_005 ( size1 : uint64 ) ( size2 : uint64 ) =
        task {
            let fname = Path.GetTempFileName()
            let fa1 = FileAccessor( fname, 1u, false )
            do! VhdxCreator.Create None fa1 0x100000u 0x100000u true 0x200000UL Blocksize.BS_512
            let! str = VhdxReader.ReadVhdx fa1
            let bat4k = str.BAT.BATRegionOffset / 4096UL |> sec4k_me.ofUInt64
            do! fa1.SetFileSize size1

            let! r = VhdxWriter.WriteUpdatedBAT fa1 str str.LoadedVarHeader [| bat4k |] size2
            Assert.StrictEqual( size2, fa1.FileSize )

            fa1.Close()
            GlbFunc.DeleteFile fname
        }

    [<Fact>]
    member _.WriteUpdatedSB_001 () =
        task {
            let fname = Path.GetTempFileName()
            let fa = FileAccessor( fname, 1u, false )
            let str = VhdxTestFunc.GenStructures 0x100000u 0x100000u 0x200000UL Blocksize.BS_512 true
            do! fa.SetFileSize 0x500000UL
            let! r = VhdxWriter.WriteUpdatedSB fa str str.LoadedVarHeader [||]
            Assert.StrictEqual(( str.LoadedVarHeader, r ))
            GlbFunc.DeleteFile fname
        }        

    [<Fact>]
    member _.WriteUpdatedSB_Fail_002 () =
        task {
            let fa = FileAccessor( "a", 1u, false, ( fun _ _ _ _ -> new Stream_Stub( p_get_Length = ( fun _ -> 0L ) ) ), ( fun _ -> true ) )
            let str = VhdxTestFunc.GenStructures 0x100000u 0x100000u 0x200000UL Blocksize.BS_512 true
            let str2 = { str with ImmHeader.LogLength = 0u }
            let! r =
                Assert.ThrowsAsync<VhdxMediaException>( fun () -> task {
                    let! _ = VhdxWriter.WriteUpdatedSB fa str2 str.LoadedVarHeader [||]
                    ()
                } )
            Assert.StartsWith( "Unexpected log area size", r.Message )
        }

    [<Fact>]
    member _.WriteUpdatedSB_002 () =
        task {
            // Create temp VHDX file
            let fname = Path.GetTempFileName()
            let fa1 = FileAccessor( fname, 1u, false )
            do! VhdxCreator.Create None fa1 0x100000u 0x100000u true 0x200000UL Blocksize.BS_512
            let! str = VhdxReader.ReadVhdx fa1
            do! fa1.SetFileSize 0xA00000UL
            fa1.Close()

            // Open the VHDX file in a way that causes the second header update to fail.
            let mutable cnt = 0
            let fc ( fn : string ) ( fm : FileMode ) ( fa : FileAccess ) ( fs : FileShare ) : Stream =
                let tmpfile = File.Open( fname, FileMode.Open, FileAccess.ReadWrite, FileShare.None )
                new Stream_Stub(
                    p_get_Length = ( fun () -> tmpfile.Length ),
                    p_SetLength = ( fun s -> tmpfile.SetLength s ),
                    p_Seek = ( fun ( s, o ) ->
                        if s = 0x10000L || s = 0x20000L then
                            cnt <- cnt + 1
                            if cnt = 3 then raise <| Exception( "xxx" )
                        tmpfile.Seek( s, o )
                    ),
                    p_WriteAsync = tmpfile.WriteAsync,
                    p_ReadAsync = tmpfile.ReadAsync,
                    p_FlushAsync = tmpfile.FlushAsync,
                    p_Close = tmpfile.Close
                )
            let fa2 = FileAccessor( fname, 1u, false, fc, fun _ -> true )
            let updatePos = 0x900000UL / 4096UL |> sec4k_me.ofUInt64
            let updateData = Array.init 4096 ( fun _ -> Random.Shared.Next() |> byte )

            let! r =
                Assert.ThrowsAsync<Exception> ( fun () -> task {
                    let! _ = VhdxWriter.WriteUpdatedSB fa2 str str.LoadedVarHeader [| struct( updatePos, ArraySegment updateData ) |]
                    ()
                })
            Assert.StrictEqual( "xxx", r.Message )

            let! str2 = VhdxReader.ReadVhdx fa2
            Assert.StrictEqual( 1, str2.Log.Length )
            Assert.StrictEqual( 1u, str2.Log.[0].DescriptorCount )
            match str2.Log.[0].Descriptors.[0] with
            | LogDescriptor.Data( dd ) ->
                Assert.StrictEqual( 0x900000UL, dd.FileOffset )
                Assert.True(( dd.LeadingBytes = updateData.[ 0 .. 7 ] ))
                Assert.True(( dd.TrailingBytes = updateData.[ 4092 .. ] ))
            | _ ->
                Assert.Fail __LINE__

            fa2.Close()
            GlbFunc.DeleteFile fname
        }

    [<Theory>]
    [<InlineData( -1, 4 )>]
    [<InlineData( 0, 4 )>]
    [<InlineData( 1, 8 )>]
    member _.WriteUpdatedSB_003 ( sd : int ) ( exp : int ) =
        task {
            let fname = Path.GetTempFileName()
            let fa1 = FileAccessor( fname, 1u, false )
            do! VhdxCreator.Create None fa1 0x100000u 0x100000u true 0x200000UL Blocksize.BS_512
            let! str = VhdxReader.ReadVhdx fa1
            do! fa1.SetFileSize 0xA00000UL
            fa1.Close()

            let mutable cnt = 0
            let fc ( fn : string ) ( fm : FileMode ) ( fa : FileAccess ) ( fs : FileShare ) : Stream =
                let tmpfile = File.Open( fname, FileMode.Open, FileAccess.ReadWrite, FileShare.None )
                new Stream_Stub(
                    p_get_Length = ( fun () -> tmpfile.Length ),
                    p_SetLength = ( fun s -> tmpfile.SetLength s ),
                    p_Seek = ( fun ( s, o ) ->
                        // Count the number of times the header is written
                        if s = 0x10000L || s = 0x20000L then
                            cnt <- cnt + 1
                        tmpfile.Seek( s, o )
                    ),
                    p_WriteAsync = tmpfile.WriteAsync,
                    p_ReadAsync = tmpfile.ReadAsync,
                    p_FlushAsync = tmpfile.FlushAsync,
                    p_Close = tmpfile.Close
                )
            let fa2 = FileAccessor( fname, 1u, false, fc, fun _ -> true )

            let wseccnt = VhdxCorrupter.Max4KSectorCountFromLogCapacity 0x100000u |> int
            let updatePos = 0x900000UL / 4096UL |> sec4k_me.ofUInt64
            let updateData = Array.init 4096 ( fun _ -> Random.Shared.Next() |> byte )
            let vsec = Array.init ( wseccnt + sd ) ( fun _ -> struct( updatePos, ArraySegment updateData ) )

            let! r = VhdxWriter.WriteUpdatedSB fa2 str str.LoadedVarHeader vsec

            Assert.StrictEqual( exp, cnt )
            Assert.StrictEqual( Guid(), r.LogGuid )
            Assert.StrictEqual( str.LoadedVarHeader.SequenceNumber + uint64 exp, r.SequenceNumber )

            fa2.Close()
            GlbFunc.DeleteFile fname
        }

    [<Theory>]
    [<InlineData( 0x100000UL, 2048UL,                  1UL,                  512 )>]
    [<InlineData( 0x100000UL, 0UL,                     2049UL,               512 )>]
    [<InlineData( 0x100000UL, 0xFFFFFFFFFFFFFFFFUL,    0xFFFFFFFFFFFFFFFFUL, 512 )>]
    member _.OutputRawData_Fail_001 ( vdsize : uint64 ) ( lba : uint64 ) ( rawblkcnt : uint64 ) ( blksize : int ) =
        task {
            let bs = if blksize = 512 then Blocksize.BS_512 else Blocksize.BS_4096
            let fname = Path.GetTempFileName()
            let fa1 = FileAccessor( fname, 1u, false )
            let str = VhdxTestFunc.GenStructures 0x100000u 0x100000u vdsize bs false
            let fs = new Stream_Stub( p_get_Length = ( fun _ -> rawblkcnt * uint64 blksize |> int64 ) )

            let! r = Assert.ThrowsAsync<VhdxMediaException>( fun () -> task {
                do! VhdxWriter.OutputRawData fs fa1 ( blkcnt_me.ofUInt64 lba ) str
            })
            Assert.StartsWith( "Out of access range", r.Message )

            fa1.Close()
            GlbFunc.DeleteFile fname
        }

    static member m_OutputRawData_Fail_002_data : obj[][] = [|
        [| BatEntryStatePB.PayloadNotPresent; |]
        [| BatEntryStatePB.PayloadUndefined;    |]
        [| BatEntryStatePB.PayloadZero;    |]
        [| BatEntryStatePB.PayloadUnapped;    |]
    |]

    [<Theory>]
    [<MemberData( "m_OutputRawData_Fail_002_data" )>]
    member _.OutputRawData_Fail_002 ( inits : BatEntryStatePB ) =
        task {
            let fname = Path.GetTempFileName()
            let fa1 = FileAccessor( fname, 1u, false )
            let str = VhdxTestFunc.GenStructures 0x100000u 0x100000u 0x100000UL Blocksize.BS_512 false
            do! fa1.SetFileSize str.LastFileSize_AtLoaded
            let datalen = 512UL

            let fs = new MemoryStream()
            for i in 0UL .. datalen - 1UL do
                fs.WriteByte( Random.Shared.Next() |> byte )
            fs.Seek( 0L, SeekOrigin.Begin ) |> ignore

            str.BAT.Payloads.[0] <- {
                str.BAT.Payloads.[0] with
                    State = BatEntryStatePB.PayloadNotPresent;
            }

            let! r =
                Assert.ThrowsAsync<VhdxMediaException>( fun () -> task {
                    do! VhdxWriter.OutputRawData fs fa1 blkcnt_me.zero64 str
                })
            Assert.StartsWith( "Payload is not allocated", r.Message )
        }

    [<Theory>]
    [<InlineData( 0x100000UL, 2048UL, 0UL, 512 )>]
    member _.OutputRawData_001 ( vdsize : uint64 ) ( lba : uint64 ) ( rawblkcnt : uint64 ) ( blksize : int ) =
        task {
            let bs = if blksize = 512 then Blocksize.BS_512 else Blocksize.BS_4096
            let fname = Path.GetTempFileName()
            let fa1 = FileAccessor( fname, 1u, false )
            let str = VhdxTestFunc.GenStructures 0x100000u 0x100000u vdsize bs false
            let fs = new Stream_Stub( p_get_Length = ( fun _ -> 0L ) )
            do! VhdxWriter.OutputRawData fs fa1 ( blkcnt_me.ofUInt64 lba ) str
            fa1.Close()
            GlbFunc.DeleteFile fname
        }

    [<Theory>]
    [<InlineData( 0x100000UL, 0UL,      1UL,    512,  0, 0UL )>]
    [<InlineData( 0xA00000UL, 0x4FFFUL, 1UL,    512,  9, 0xFFE00UL )>]
    [<InlineData( 0x100000UL, 0UL,      1UL,    4096, 0, 0UL )>]
    [<InlineData( 0xA00000UL, 0x9FFUL,  1UL,    4096, 9, 0xFF000UL )>]
    [<InlineData( 0x100000UL, 0UL,      2048UL, 512,  0, 0UL )>]
    member _.OutputRawData_002 ( vdsize : uint64 ) ( lba : uint64 ) ( rawblkcnt : uint64 ) ( blksize : int ) ( pbidx : int ) ( offset : uint64 ) =
        task {
            let bs = if blksize = 512 then Blocksize.BS_512 else Blocksize.BS_4096
            let fname = Path.GetTempFileName()
            let fa1 = FileAccessor( fname, 1u, false )
            let str = VhdxTestFunc.GenStructures 0x100000u 0x100000u vdsize bs false
            do! fa1.SetFileSize str.LastFileSize_AtLoaded
            let datalen = rawblkcnt * ( uint64 blksize )

            let fs = new MemoryStream()
            for i in 0UL .. datalen - 1UL do
                fs.WriteByte( Random.Shared.Next() |> byte )
            fs.Seek( 0L, SeekOrigin.Begin ) |> ignore

            do! VhdxWriter.OutputRawData fs fa1 ( blkcnt_me.ofUInt64 lba ) str

            let rdata = Array.zeroCreate<byte>( int32 datalen )
            do! fa1.ReadArray ( str.BAT.Payloads.[ pbidx ].FileOffset + offset ) rdata

            fs.Seek( 0L, SeekOrigin.Begin ) |> ignore
            for i in 0UL .. datalen - 1UL do
                let b1 = fs.ReadByte() |> byte
                Assert.StrictEqual( b1, rdata.[ int32 i ] )

            fa1.Close()
            GlbFunc.DeleteFile fname
        }

    static member m_OutputRawData_003_data : obj[][] = [|
        [| BatEntryStatePB.PayloadFullyPresent; |]
        [| BatEntryStatePB.PayloadPartiallyPresent;    |]
    |]

    [<Theory>]
    [<MemberData( "m_OutputRawData_003_data" )>]
    member _.OutputRawData_003 ( inits : BatEntryStatePB ) =
        task {
            let fname = Path.GetTempFileName()
            let fa1 = FileAccessor( fname, 1u, false )
            let str = VhdxTestFunc.GenStructures 0x100000u 0x100000u 0x100000UL Blocksize.BS_512 false
            do! fa1.SetFileSize str.LastFileSize_AtLoaded
            let datalen = 512UL

            let fs = new MemoryStream()
            for i in 0UL .. datalen - 1UL do
                fs.WriteByte( Random.Shared.Next() |> byte )
            fs.Seek( 0L, SeekOrigin.Begin ) |> ignore

            str.BAT.Payloads.[0] <- {
                str.BAT.Payloads.[0] with
                    State = inits;
            }

            do! VhdxWriter.OutputRawData fs fa1 blkcnt_me.zero64 str

            let rdata = Array.zeroCreate<byte>( int32 datalen )
            do! fa1.ReadArray ( str.BAT.Payloads.[0].FileOffset ) rdata

            fs.Seek( 0L, SeekOrigin.Begin ) |> ignore
            for i in 0UL .. datalen - 1UL do
                let b1 = fs.ReadByte() |> byte
                Assert.StrictEqual( b1, rdata.[ int32 i ] )

            fa1.Close()
            GlbFunc.DeleteFile fname
        }

    [<Theory>]
    [<InlineData( 0, "Specified RAW data is empty" )>]
    [<InlineData( 15, "RAW data length must be multiple of sector size" )>]
    member _.Write_Fail_001 ( rawlen : int ) ( expmsg : string ) =
        VhdxTestFunc.CreateDynamicVHDXFileAndTest( fun fa -> task {
            let rawfname = Path.GetTempFileName()
            File.WriteAllBytes ( rawfname, Array.zeroCreate<byte> rawlen )
            try
                let! r =
                    Assert.ThrowsAsync<VhdxMediaException>( fun () -> task {
                        do! VhdxWriter.Write fa rawfname blkcnt_me.zero64
                    })
                Assert.StartsWith( expmsg, r.Message )
            finally
                GlbFunc.DeleteFile rawfname
        })

    [<Theory>]
    [<InlineData( 0UL, 0, 0UL )>]
    [<InlineData( 2047UL, 0, 1048064UL )>]
    [<InlineData( 2048UL, 1, 0UL )>]
    member _.Write_Success_001 ( lba : uint64 ) ( pi : int ) ( offset : uint64 ) =
        VhdxTestFunc.CreateDynamicVHDXFileAndTest( fun fa -> task {
            let rawfname = Path.GetTempFileName()
            GlbFunc.CreateRandomFile rawfname 512
            try
                do! VhdxWriter.Write fa rawfname ( blkcnt_me.ofUInt64 lba )

                let! str = VhdxReader.ReadVhdx fa
                Assert.StrictEqual( BatEntryStatePB.PayloadFullyPresent, str.BAT.Payloads.[pi].State )
                let result1 = Array.zeroCreate<byte> 512
                do! fa.ReadArray ( str.BAT.Payloads.[pi].FileOffset + offset ) result1
                let result2 = File.ReadAllBytes rawfname
                Assert.True(( result2 = result1 ))

            finally
                GlbFunc.DeleteFile rawfname
        })

    [<Theory>]
    [<InlineData( 0UL, 0, 0UL )>]
    [<InlineData( 2047UL, 0, 1048064UL )>]
    [<InlineData( 2048UL, 1, 0UL )>]
    member _.Write_Success_002 ( lba : uint64 ) ( pi : int ) ( offset : uint64 ) =
        VhdxTestFunc.CreateDifferencingVHDXFileAndTest 0x4000000UL Blocksize.BS_512 0x100000u 0x100000u ( fun _ cfa -> task {
            let rawfname = Path.GetTempFileName()
            GlbFunc.CreateRandomFile rawfname 512
            try
                do! VhdxWriter.Write cfa rawfname ( blkcnt_me.ofUInt64 lba )

                let! str = VhdxReader.ReadVhdx cfa
                Assert.StrictEqual( BatEntryStatePB.PayloadPartiallyPresent, str.BAT.Payloads.[pi].State )
                let result1 = Array.zeroCreate<byte> 512
                do! cfa.ReadArray ( str.BAT.Payloads.[pi].FileOffset + offset ) result1
                let result2 = File.ReadAllBytes rawfname
                Assert.True(( result2 = result1 ))

                let struct( sbIdx, bytePos, bitPos ) = VhdxCommons.LBAtoSectorBitmapIndex ( blkcnt_me.ofUInt64 lba ) str
                let bitValue = ( str.BAT.SectorBitmap.[ int sbIdx ].Bitmap.[ int bytePos ]  >>> ( int32 bitPos ) ) &&& 1uy
                Assert.StrictEqual( 1uy, bitValue )

            finally
                GlbFunc.DeleteFile rawfname
        })

    [<Fact>]
    member _.Write_Success_003() =
        VhdxTestFunc.CreateDynamicVHDXFileAndTest( fun fa -> task {
            let! str1 = VhdxReader.ReadVhdx fa
            let logLength = int32 str1.ImmHeader.LogLength
            let logGuid = Guid.NewGuid()
            let lastFileSize = fa.FileSize
            let logData =
                VhdxTestFunc.GenLogData
                    logLength
                    0
                    [| { PatchPosition = 0; PatchData = [||]; Descriptor = [||] } |]
                    logGuid
                    1UL
                    lastFileSize
                    lastFileSize
            let hdBytes =
                VhdxTestFunc.GenHeaderBytes
                    str1.ImmHeader
                    { str1.LoadedVarHeader with LogGuid = logGuid }
            do! fa.Write str1.ImmHeader.LogOffset (ArraySegment logData)
            do! fa.Write 65536UL (ArraySegment hdBytes)
            do! fa.Write 131072UL (ArraySegment [| 0xFFuy; 0xFFuy; 0xFFuy; 0xFFuy |])

            let rawfname = Path.GetTempFileName()
            File.WriteAllBytes( rawfname, Array.zeroCreate<byte> 512 )
            try
                do! VhdxWriter.Write fa rawfname blkcnt_me.zero64
            finally
                GlbFunc.DeleteFile rawfname
        })

    [<Fact>]
    member _.Write_Success_004 () =
        VhdxTestFunc.CreateDynamicVHDXFileAndTest( fun fa -> task {
            let rawfname = Path.GetTempFileName()
            GlbFunc.CreateRandomFile rawfname 0x4000000
            try
                do! VhdxWriter.Write fa rawfname blkcnt_me.zero64
                let! r = VhdxToRaw.CompareVHDX_RAW fa rawfname
                Assert.True r
            finally
                GlbFunc.DeleteFile rawfname
        })

    [<Theory>]
    [<InlineData( 0x00UL,    0x4000200L )>]
    [<InlineData( 0x20000UL, 512L )>]
    member _.Write_Fail_002 ( lba : uint64 ) ( rawlen : int64 ) =
        VhdxTestFunc.CreateDynamicVHDXFileAndTest( fun fa -> task {
            let rawfname = Path.GetTempFileName()
            use rawf = File.Open( rawfname, FileMode.Open, FileAccess.Write )
            rawf.SetLength( rawlen )
            rawf.Close()
            rawf.Dispose()

            try
                let! r =
                    Assert.ThrowsAsync<VhdxMediaException>( fun () -> task {
                        do! VhdxWriter.Write fa rawfname ( blkcnt_me.ofUInt64 lba )
                    })
                Assert.StartsWith( "The target write range is outside the bounds of the virtual disk image", r.Message )
            finally
                GlbFunc.DeleteFile rawfname
        })
