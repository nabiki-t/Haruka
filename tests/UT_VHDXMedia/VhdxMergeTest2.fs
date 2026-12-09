//=============================================================================
// Haruka Software Storage.
// VhdxMergeTest2.fs : Test cases for VhdxMerge class.
//

//=============================================================================
// Namespace declaration

namespace Haruka.Test.UT.VHDXMedia

//=============================================================================
// Import declaration

open System
open System.IO
open System.Threading.Tasks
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

type VhdxMerge_Test2 () =

    static member m_UpdateBATForMergeIntermediate_Fail_001_data : obj[][] = [|
        [| 0; Blocksize.BS_512; Blocksize.BS_512; 0x100000UL; 0x100000UL; "updateLbaBuf must not be empty" |];
        [| 1; Blocksize.BS_512; Blocksize.BS_4096; 0x100000UL; 0x100000UL; "Logical Sector Size unmatch" |];
        [| 1; Blocksize.BS_512; Blocksize.BS_512; 0x100000UL; 0x200000UL; "Virtual Disk Size unmatch" |];
    |]

    [<Theory>]
    [<MemberData( "m_UpdateBATForMergeIntermediate_Fail_001_data" )>]
    member _.UpdateBATForMergeIntermediate_Fail_001 ( bufsize : int ) ( bs1 : Blocksize ) ( bs2 : Blocksize ) ( vds1 : uint64 ) ( vds2 : uint64 ) ( expmsg : string ) =
        let dstr = VhdxTestFunc.GenStructures 0x100000u 0x100000u vds1 bs1 true
        let mstr = VhdxTestFunc.GenStructures 0x100000u 0x100000u vds2 bs2 true
        let r =
            Assert.ThrowsAny<VhdxMediaException>( fun _ ->
                let v = Array.zeroCreate< struct( BLKCNT64_T * BLKCNT32_T ) > bufsize
                VhdxMerge.UpdateBATForMergeIntermediate dstr mstr mstr.LastFileSize_AtLoaded blkcnt_me.zero64 v |> ignore
            )
        Assert.StartsWith( expmsg, r.Message )

    static member m_UpdateBATForMergeIntermediate_Fail_002_data : obj[][] = [|
        [| 0u; 0x100000u; |];
        [| 0x100000u; 0u; |];
    |]

    [<Theory>]
    [<MemberData( "m_UpdateBATForMergeIntermediate_Fail_002_data" )>]
    member _.UpdateBATForMergeIntermediate_Fail_002 ( pb1 : uint32 ) ( pb2 : uint32 ) =
        let dstr = VhdxTestFunc.GenStructures 0x100000u 0x100000u 0x100000UL Blocksize.BS_512 true
        let mstr = VhdxTestFunc.GenStructures 0x100000u 0x100000u 0x100000UL Blocksize.BS_512 true
        let dstr2 = { dstr with VDI.PayloadBlockSize = pb1; }
        let mstr2 = { mstr with VDI.PayloadBlockSize = pb2; }
        let r =
            Assert.ThrowsAny<VhdxMediaException>( fun _ ->
                let v = Array.zeroCreate< struct( BLKCNT64_T * BLKCNT32_T ) > 1
                VhdxMerge.UpdateBATForMergeIntermediate dstr2 mstr2 mstr2.LastFileSize_AtLoaded blkcnt_me.zero64 v |> ignore
            )
        Assert.StartsWith( "Unexpected payload block size", r.Message )

    [<Theory>]
    [<InlineData( false, true )>]
    [<InlineData( true, false )>]
    [<InlineData( false, false )>]
    member _.UpdateBATForMergeIntermediate_Fail_003 ( ph1 : bool ) ( ph2 : bool ) =
        let dstr = VhdxTestFunc.GenStructures 0x100000u 0x100000u 0x100000UL Blocksize.BS_512 true
        let mstr = VhdxTestFunc.GenStructures 0x100000u 0x100000u 0x100000UL Blocksize.BS_512 true
        let dstr2 = { dstr with VDI.HasParent = ph1; }
        let mstr2 = { mstr with VDI.HasParent = ph2; }
        let r =
            Assert.ThrowsAny<VhdxMediaException>( fun _ ->
                let v = Array.zeroCreate< struct( BLKCNT64_T * BLKCNT32_T ) > 1
                VhdxMerge.UpdateBATForMergeIntermediate dstr2 mstr2 mstr2.LastFileSize_AtLoaded blkcnt_me.zero64 v |> ignore
            )
        Assert.StartsWith( "A both VHDX file must have a parent", r.Message )

    [<Theory>]
    [<InlineData( 0, "Sector bitmap in the parent VHDX file is not allocated" )>]
    [<InlineData( 1, "Sector bitmap in the child VHDX file is not allocated" )>]
    member _.UpdateBATForMergeIntermediate_Fail_004 ( zidx : int32 ) ( expmsg : string ) =
        let dstr = VhdxTestFunc.GenStructures 0x100000u 0x100000u 0x100000UL Blocksize.BS_512 true
        let mstr = VhdxTestFunc.GenStructures 0x100000u 0x100000u 0x100000UL Blocksize.BS_512 true
        let vstr = [| dstr; mstr; |]

        vstr.[zidx].BAT.SectorBitmap
        |> Array.iteri( fun idx itr ->
            vstr.[ zidx ].BAT.SectorBitmap.[ idx ] <- { itr with Bitmap = Array.empty; }
        )
        let r =
            Assert.ThrowsAny<VhdxMediaException>( fun _ ->
                let v = Array.zeroCreate< struct( BLKCNT64_T * BLKCNT32_T ) > 1
                VhdxMerge.UpdateBATForMergeIntermediate vstr.[0] vstr.[1] vstr.[1].LastFileSize_AtLoaded blkcnt_me.zero64 v |> ignore
            )
        Assert.StartsWith( expmsg, r.Message )

    static member m_UpdateBATForMergeIntermediate_Fail_005_data : obj[][] = [|
        [| 0x100000UL; Blocksize.BS_512; 2048UL; |];
        [| 0x100000UL; Blocksize.BS_4096; 256UL; |];
    |]

    [<Theory>]
    [<MemberData( "m_UpdateBATForMergeIntermediate_Fail_005_data" )>]
    member _.UpdateBATForMergeIntermediate_Fail_005 ( vdsize : uint64 ) ( bs : Blocksize ) ( lba : uint64 ) =
        let dstr = VhdxTestFunc.GenStructures 0x100000u 0x100000u vdsize bs true
        let mstr = VhdxTestFunc.GenStructures 0x100000u 0x100000u vdsize bs true
        let r =
            Assert.ThrowsAny<VhdxMediaException>( fun _ ->
                let v = Array.zeroCreate< struct( BLKCNT64_T * BLKCNT32_T ) > 1
                VhdxMerge.UpdateBATForMergeIntermediate dstr mstr mstr.LastFileSize_AtLoaded ( blkcnt_me.ofUInt64 lba ) v |> ignore
            )
        Assert.StartsWith( "The value of startLba is out of range", r.Message )

    static member m_UpdateBATForMergeIntermediate_001_data : obj[][] = [|
        [| BatEntryStatePB.PayloadNotPresent; |];
        [| BatEntryStatePB.PayloadUndefined; |];
        [| BatEntryStatePB.PayloadUnapped; |];
    |]

    // If the parent payload is unallocated or undefined,
    // the copy range is not updated, and processing continues to the end of the disk.
    [<Theory>]
    [<MemberData( "m_UpdateBATForMergeIntermediate_001_data" )>]
    member _.UpdateBATForMergeIntermediate_001 ( dstate : BatEntryStatePB ) =
        let dstr = VhdxTestFunc.GenStructures 0x100000u 0x100000u 0x100000UL Blocksize.BS_512 true
        let mstr = VhdxTestFunc.GenStructures 0x100000u 0x100000u 0x100000UL Blocksize.BS_512 true
        dstr.BAT.Payloads.[0] <- { dstr.BAT.Payloads.[0] with State = dstate }

        let updateLbaBuf = [| struct( blkcnt_me.ofUInt64 123UL, blkcnt_me.ofUInt32 456u ) |]
        let required, updatedPB, updatedSB, nextLba =
            VhdxMerge.UpdateBATForMergeIntermediate dstr mstr mstr.LastFileSize_AtLoaded blkcnt_me.zero64 updateLbaBuf

        Assert.StrictEqual( mstr.LastFileSize_AtLoaded, required )
        Assert.Empty updatedPB
        Assert.Empty updatedSB
        Assert.StrictEqual( blkcnt_me.ofUInt64 2048UL, nextLba )
        let struct( start, count ) = updateLbaBuf.[0]
        Assert.StrictEqual( blkcnt_me.ofUInt64 UInt64.MaxValue, start )
        Assert.StrictEqual( blkcnt_me.ofUInt32 UInt32.MaxValue, count )

    // If the payload sizes of the parent and child differ,
    // the copy range is split at the respective payload boundaries.
    static member m_UpdateBATForMergeIntermediate_002_data : obj[][] = [|
        [| 0x180000u; 0x280000u; 3072UL; 2048UL; |];
        [| 0x280000u; 0x180000u; 3072UL; 2048UL; |];
    |]

    [<Theory>]
    [<MemberData( "m_UpdateBATForMergeIntermediate_002_data" )>]
    member _.UpdateBATForMergeIntermediate_002 ( parentPbSize : uint32 ) ( childPbSize : uint32 ) ( firstRangeCount : uint64 ) ( secondRangeCount : uint64 ) =
        let dstr = VhdxTestFunc.GenStructures 0x100000u parentPbSize 0xC00000UL Blocksize.BS_512 true
        let mstr = VhdxTestFunc.GenStructures 0x100000u childPbSize 0xC00000UL Blocksize.BS_512 true
        Array.iteri( fun idx itr -> dstr.BAT.Payloads.[idx] <- { itr with State = BatEntryStatePB.PayloadFullyPresent } ) dstr.BAT.Payloads
        Array.iteri( fun idx itr -> mstr.BAT.Payloads.[idx] <- { itr with State = BatEntryStatePB.PayloadPartiallyPresent } ) mstr.BAT.Payloads
        Array.iter( fun itr -> Array.fill itr.Bitmap 0 itr.Bitmap.Length 0uy ) mstr.BAT.SectorBitmap

        let updateLbaBuf = Array.zeroCreate<struct( BLKCNT64_T * BLKCNT32_T )> 2
        let _, _, _, nextLba =
            VhdxMerge.UpdateBATForMergeIntermediate dstr mstr mstr.LastFileSize_AtLoaded blkcnt_me.zero64 updateLbaBuf

        let struct( start1, count1 ) = updateLbaBuf.[0]
        let struct( start2, count2 ) = updateLbaBuf.[1]
        Assert.StrictEqual( blkcnt_me.zero64, start1 )
        Assert.StrictEqual( blkcnt_me.ofUInt32 ( uint32 firstRangeCount ), count1 )
        Assert.StrictEqual( blkcnt_me.ofUInt64 firstRangeCount, start2 )
        Assert.StrictEqual( blkcnt_me.ofUInt32 ( uint32 secondRangeCount ), count2 )
        Assert.StrictEqual( blkcnt_me.ofUInt64 5120UL, nextLba )

    // If an unallocated region within the parent payload is encountered, the copy range is split.
    [<Fact>]
    member _.UpdateBATForMergeIntermediate_003 () =
        let dstr = VhdxTestFunc.GenStructures 0x100000u 0x100000u 0x300000UL Blocksize.BS_512 true
        let mstr = VhdxTestFunc.GenStructures 0x100000u 0x100000u 0x300000UL Blocksize.BS_512 true
        dstr.BAT.Payloads.[0] <- { dstr.BAT.Payloads.[0] with State = BatEntryStatePB.PayloadFullyPresent }
        dstr.BAT.Payloads.[1] <- { dstr.BAT.Payloads.[1] with State = BatEntryStatePB.PayloadNotPresent }
        dstr.BAT.Payloads.[2] <- { dstr.BAT.Payloads.[2] with State = BatEntryStatePB.PayloadFullyPresent }
        Array.iteri( fun idx itr -> mstr.BAT.Payloads.[idx] <- { itr with State = BatEntryStatePB.PayloadPartiallyPresent } ) mstr.BAT.Payloads
        Array.iter( fun itr -> Array.fill itr.Bitmap 0 itr.Bitmap.Length 0uy ) mstr.BAT.SectorBitmap

        let updateLbaBuf = Array.zeroCreate<struct( BLKCNT64_T * BLKCNT32_T )> 2
        let _, _, _, nextLba =
            VhdxMerge.UpdateBATForMergeIntermediate dstr mstr mstr.LastFileSize_AtLoaded blkcnt_me.zero64 updateLbaBuf

        Assert.StrictEqual( blkcnt_me.ofUInt64 6144UL, nextLba )
        let struct( start1, count1 ) = updateLbaBuf.[0]
        let struct( start2, count2 ) = updateLbaBuf.[1]
        Assert.StrictEqual( blkcnt_me.zero64, start1 )
        Assert.StrictEqual( blkcnt_me.ofUInt32 2048u, count1 )
        Assert.StrictEqual( blkcnt_me.ofUInt64 4096UL, start2 )
        Assert.StrictEqual( blkcnt_me.ofUInt32 2048u, count2 )

    // If the end of the virtual disk does not align with a payload boundary,
    // include the partial LBA count up to the end in the copy range.
    [<Fact>]
    member _.UpdateBATForMergeIntermediate_004 () =
        let dstr = VhdxTestFunc.GenStructures 0x100000u 0x100000u 0x180000UL Blocksize.BS_512 true
        let mstr = VhdxTestFunc.GenStructures 0x100000u 0x100000u 0x180000UL Blocksize.BS_512 true
        dstr.BAT.Payloads.[0] <- { dstr.BAT.Payloads.[0] with State = BatEntryStatePB.PayloadFullyPresent }
        dstr.BAT.Payloads.[1] <- { dstr.BAT.Payloads.[1] with State = BatEntryStatePB.PayloadFullyPresent }
        Array.iteri( fun idx itr -> mstr.BAT.Payloads.[idx] <- { itr with State = BatEntryStatePB.PayloadPartiallyPresent } ) mstr.BAT.Payloads
        Array.iter( fun itr -> Array.fill itr.Bitmap 0 itr.Bitmap.Length 0uy ) mstr.BAT.SectorBitmap

        let updateLbaBuf = Array.zeroCreate<struct( BLKCNT64_T * BLKCNT32_T )> 2
        let _, _, _, nextLba =
            VhdxMerge.UpdateBATForMergeIntermediate dstr mstr mstr.LastFileSize_AtLoaded blkcnt_me.zero64 updateLbaBuf

        Assert.StrictEqual( blkcnt_me.ofUInt64 3072UL, nextLba )
        let struct( start1, count1 ) = updateLbaBuf.[0]
        let struct( start2, count2 ) = updateLbaBuf.[1]
        Assert.StrictEqual( blkcnt_me.zero64, start1 )
        Assert.StrictEqual( blkcnt_me.ofUInt32 2048u, count1 )
        Assert.StrictEqual( blkcnt_me.ofUInt64 2048UL, start2 )
        Assert.StrictEqual( blkcnt_me.ofUInt32 1024u, count2 )

    // If processing begins at a payload boundary, it starts from that boundary and returns the next boundary.
    [<Fact>]
    member _.UpdateBATForMergeIntermediate_005 () =
        let dstr = VhdxTestFunc.GenStructures 0x100000u 0x100000u 0x200000UL Blocksize.BS_512 true
        let mstr = VhdxTestFunc.GenStructures 0x100000u 0x100000u 0x200000UL Blocksize.BS_512 true
        dstr.BAT.Payloads.[1] <- { dstr.BAT.Payloads.[1] with State = BatEntryStatePB.PayloadPartiallyPresent }
        mstr.BAT.Payloads.[1] <- { mstr.BAT.Payloads.[1] with State = BatEntryStatePB.PayloadPartiallyPresent }
        Array.fill dstr.BAT.SectorBitmap.[0].Bitmap 0 dstr.BAT.SectorBitmap.[0].Bitmap.Length 0xFFuy

        let updateLbaBuf = Array.zeroCreate<struct( BLKCNT64_T * BLKCNT32_T )> 1
        let _, _, _, nextLba =
            VhdxMerge.UpdateBATForMergeIntermediate dstr mstr mstr.LastFileSize_AtLoaded ( blkcnt_me.ofUInt64 2048UL ) updateLbaBuf

        Assert.StrictEqual( blkcnt_me.ofUInt64 4096UL, nextLba )
        let struct( start, count ) = updateLbaBuf.[0]
        Assert.StrictEqual( blkcnt_me.ofUInt64 2048UL, start )
        Assert.StrictEqual( blkcnt_me.ofUInt32 2048u, count )

    // If starting from the final LBA, only that single sector is processed.
    [<Fact>]
    member _.UpdateBATForMergeIntermediate_006 () =
        let dstr = VhdxTestFunc.GenStructures 0x100000u 0x100000u 0x100000UL Blocksize.BS_512 true
        let mstr = VhdxTestFunc.GenStructures 0x100000u 0x100000u 0x100000UL Blocksize.BS_512 true
        dstr.BAT.Payloads.[0] <- { dstr.BAT.Payloads.[0] with State = BatEntryStatePB.PayloadFullyPresent }
        mstr.BAT.Payloads.[0] <- { mstr.BAT.Payloads.[0] with State = BatEntryStatePB.PayloadPartiallyPresent }

        let updateLbaBuf = Array.zeroCreate<struct( BLKCNT64_T * BLKCNT32_T )> 1
        let _, _, _, nextLba =
            VhdxMerge.UpdateBATForMergeIntermediate dstr mstr mstr.LastFileSize_AtLoaded ( blkcnt_me.ofUInt64 2047UL ) updateLbaBuf

        Assert.StrictEqual( blkcnt_me.ofUInt64 2048UL, nextLba )
        let struct( start, count ) = updateLbaBuf.[0]
        Assert.StrictEqual( blkcnt_me.ofUInt64 2047UL, start )
        Assert.StrictEqual( blkcnt_me.one32, count )

    // If updateLbaBuf becomes full, it returns the next unprocessed LBA.
    [<Fact>]
    member _.UpdateBATForMergeIntermediate_007 () =
        let dstr = VhdxTestFunc.GenStructures 0x100000u 0x100000u 0x100000UL Blocksize.BS_512 true
        let mstr = VhdxTestFunc.GenStructures 0x100000u 0x100000u 0x100000UL Blocksize.BS_512 true
        dstr.BAT.Payloads.[0] <- { dstr.BAT.Payloads.[0] with State = BatEntryStatePB.PayloadFullyPresent }
        mstr.BAT.Payloads.[0] <- { mstr.BAT.Payloads.[0] with State = BatEntryStatePB.PayloadPartiallyPresent }
        mstr.BAT.SectorBitmap.[0].Bitmap.[0] <- 0x02uy

        let updateLbaBuf = Array.zeroCreate<struct( BLKCNT64_T * BLKCNT32_T )> 1
        let _, updatedPB, updatedSB, nextLba =
            VhdxMerge.UpdateBATForMergeIntermediate dstr mstr mstr.LastFileSize_AtLoaded blkcnt_me.zero64 updateLbaBuf

        Assert.StrictEqual( blkcnt_me.ofUInt64 2UL, nextLba )
        Assert.Empty updatedPB
        Assert.True( updatedSB.Count > 0 )
        let struct( start, count ) = updateLbaBuf.[0]
        Assert.StrictEqual( blkcnt_me.zero64, start )
        Assert.StrictEqual( blkcnt_me.one32, count )

    static member m_UpdateBATForMergeIntermediate_008_data : obj[][] = [|
        [| BatEntryStatePB.PayloadNotPresent;       false; BatEntryStatePB.PayloadNotPresent;       false; false; |];
        [| BatEntryStatePB.PayloadNotPresent;       false; BatEntryStatePB.PayloadUndefined;        false; false; |];
        [| BatEntryStatePB.PayloadNotPresent;       false; BatEntryStatePB.PayloadUnapped;          false; false; |];
        [| BatEntryStatePB.PayloadNotPresent;       false; BatEntryStatePB.PayloadZero;             false; false; |];
        [| BatEntryStatePB.PayloadNotPresent;       false; BatEntryStatePB.PayloadFullyPresent;     false; false; |];
        [| BatEntryStatePB.PayloadNotPresent;       false; BatEntryStatePB.PayloadPartiallyPresent; false; false; |];
        [| BatEntryStatePB.PayloadNotPresent;       false; BatEntryStatePB.PayloadPartiallyPresent; true;  false; |];
        [| BatEntryStatePB.PayloadUndefined;        false; BatEntryStatePB.PayloadNotPresent;       false; false; |];
        [| BatEntryStatePB.PayloadUndefined;        false; BatEntryStatePB.PayloadUndefined;        false; false; |];
        [| BatEntryStatePB.PayloadUndefined;        false; BatEntryStatePB.PayloadUnapped;          false; false; |];
        [| BatEntryStatePB.PayloadUndefined;        false; BatEntryStatePB.PayloadZero;             false; false; |];
        [| BatEntryStatePB.PayloadUndefined;        false; BatEntryStatePB.PayloadFullyPresent;     false; false; |];
        [| BatEntryStatePB.PayloadUndefined;        false; BatEntryStatePB.PayloadPartiallyPresent; false; false; |];
        [| BatEntryStatePB.PayloadUndefined;        false; BatEntryStatePB.PayloadPartiallyPresent; true;  false; |];
        [| BatEntryStatePB.PayloadUnapped;          false; BatEntryStatePB.PayloadNotPresent;       false; false; |];
        [| BatEntryStatePB.PayloadUnapped;          false; BatEntryStatePB.PayloadUndefined;        false; false; |];
        [| BatEntryStatePB.PayloadUnapped;          false; BatEntryStatePB.PayloadUnapped;          false; false; |];
        [| BatEntryStatePB.PayloadUnapped;          false; BatEntryStatePB.PayloadZero;             false; false; |];
        [| BatEntryStatePB.PayloadUnapped;          false; BatEntryStatePB.PayloadFullyPresent;     false; false; |];
        [| BatEntryStatePB.PayloadUnapped;          false; BatEntryStatePB.PayloadPartiallyPresent; false; false; |];
        [| BatEntryStatePB.PayloadUnapped;          false; BatEntryStatePB.PayloadPartiallyPresent; true;  false; |];
        [| BatEntryStatePB.PayloadZero;             false; BatEntryStatePB.PayloadNotPresent;       false; true;  |];
        [| BatEntryStatePB.PayloadZero;             false; BatEntryStatePB.PayloadUndefined;        false; true;  |];
        [| BatEntryStatePB.PayloadZero;             false; BatEntryStatePB.PayloadUnapped;          false; true;  |];
        [| BatEntryStatePB.PayloadZero;             false; BatEntryStatePB.PayloadZero;             false; false; |];
        [| BatEntryStatePB.PayloadZero;             false; BatEntryStatePB.PayloadFullyPresent;     false; false; |];
        [| BatEntryStatePB.PayloadZero;             false; BatEntryStatePB.PayloadPartiallyPresent; false; true;  |];
        [| BatEntryStatePB.PayloadZero;             false; BatEntryStatePB.PayloadPartiallyPresent; true;  false; |];
        [| BatEntryStatePB.PayloadFullyPresent;     false; BatEntryStatePB.PayloadNotPresent;       false; true;  |];
        [| BatEntryStatePB.PayloadFullyPresent;     false; BatEntryStatePB.PayloadUndefined;        false; true;  |];
        [| BatEntryStatePB.PayloadFullyPresent;     false; BatEntryStatePB.PayloadUnapped;          false; true;  |];
        [| BatEntryStatePB.PayloadFullyPresent;     false; BatEntryStatePB.PayloadZero;             false; false; |];
        [| BatEntryStatePB.PayloadFullyPresent;     false; BatEntryStatePB.PayloadFullyPresent;     false; false; |];
        [| BatEntryStatePB.PayloadFullyPresent;     false; BatEntryStatePB.PayloadPartiallyPresent; false; true;  |];
        [| BatEntryStatePB.PayloadFullyPresent;     false; BatEntryStatePB.PayloadPartiallyPresent; true;  false; |];
        [| BatEntryStatePB.PayloadPartiallyPresent; false; BatEntryStatePB.PayloadNotPresent;       false; false; |];
        [| BatEntryStatePB.PayloadPartiallyPresent; true;  BatEntryStatePB.PayloadNotPresent;       false; true;  |];
        [| BatEntryStatePB.PayloadPartiallyPresent; false; BatEntryStatePB.PayloadUndefined;        false; false; |];
        [| BatEntryStatePB.PayloadPartiallyPresent; true;  BatEntryStatePB.PayloadUndefined;        false; true;  |];
        [| BatEntryStatePB.PayloadPartiallyPresent; false; BatEntryStatePB.PayloadUnapped;          false; false; |];
        [| BatEntryStatePB.PayloadPartiallyPresent; true;  BatEntryStatePB.PayloadUnapped;          false; true;  |];
        [| BatEntryStatePB.PayloadPartiallyPresent; false; BatEntryStatePB.PayloadZero;             false; false; |];
        [| BatEntryStatePB.PayloadPartiallyPresent; true;  BatEntryStatePB.PayloadZero;             false; false; |];
        [| BatEntryStatePB.PayloadPartiallyPresent; false; BatEntryStatePB.PayloadFullyPresent;     false; false; |];
        [| BatEntryStatePB.PayloadPartiallyPresent; true;  BatEntryStatePB.PayloadFullyPresent;     false; false; |];
        [| BatEntryStatePB.PayloadPartiallyPresent; false; BatEntryStatePB.PayloadPartiallyPresent; false; false; |];
        [| BatEntryStatePB.PayloadPartiallyPresent; false; BatEntryStatePB.PayloadPartiallyPresent; true;  false; |];
        [| BatEntryStatePB.PayloadPartiallyPresent; true;  BatEntryStatePB.PayloadPartiallyPresent; false; true;  |];
        [| BatEntryStatePB.PayloadPartiallyPresent; true;  BatEntryStatePB.PayloadPartiallyPresent; true;  false; |];
    |]

    [<Theory>]
    [<MemberData( "m_UpdateBATForMergeIntermediate_008_data" )>]
    member _.UpdateBATForMergeIntermediate_008
        ( dstate : BatEntryStatePB ) ( dSBUsed : bool )
        ( mstate : BatEntryStatePB ) ( mSBUsed : bool ) ( copyExpected : bool ) =

        let dstr = VhdxTestFunc.GenStructures 0x100000u 0x100000u 0x100000UL Blocksize.BS_512 true
        let mstr = VhdxTestFunc.GenStructures 0x100000u 0x100000u 0x100000UL Blocksize.BS_512 true
        dstr.BAT.Payloads.[0] <- { dstr.BAT.Payloads.[0] with State = dstate }
        mstr.BAT.Payloads.[0] <- { mstr.BAT.Payloads.[0] with State = mstate }

        Array.Fill( dstr.BAT.SectorBitmap.[0].Bitmap, if dSBUsed then 0xFFuy else 0uy )
        Array.Fill( mstr.BAT.SectorBitmap.[0].Bitmap, if mSBUsed then 0xFFuy else 0uy )

        let updateLbaBuf =
            Array.init 2 ( fun _ -> struct( blkcnt_me.ofUInt64 UInt64.MaxValue, blkcnt_me.ofUInt32 UInt32.MaxValue ) )

        let required, updatedPB, updatedSB, nextLba =
            VhdxMerge.UpdateBATForMergeIntermediate dstr mstr mstr.LastFileSize_AtLoaded blkcnt_me.zero64 updateLbaBuf

        Assert.InRange( blkcnt_me.toUInt64 nextLba, 1UL, 2048UL )
        let struct( start, count ) = updateLbaBuf.[0]
        if copyExpected then
            Assert.NotStrictEqual( blkcnt_me.ofUInt64 UInt64.MaxValue, start )
            Assert.True( blkcnt_me.toUInt32 count > 0u )
            Assert.True( required >= mstr.LastFileSize_AtLoaded )
            Assert.True( updatedPB.Count > 0 )
        else
            Assert.StrictEqual( blkcnt_me.ofUInt64 UInt64.MaxValue, start )
            Assert.StrictEqual( blkcnt_me.ofUInt32 UInt32.MaxValue, count )
            Assert.StrictEqual( mstr.LastFileSize_AtLoaded, required )
            Assert.Empty updatedPB
            Assert.Empty updatedSB

    [<Theory>]
    [<MemberData( "m_UpdateBATForMergeIntermediate_008_data" )>]
    member _.UpdateBATForMergeIntermediate_009
        ( dstate : BatEntryStatePB ) ( dSBUsed : bool )
        ( mstate : BatEntryStatePB ) ( mSBUsed : bool ) ( copyExpected : bool ) =

        let dstr = VhdxTestFunc.GenStructures 0x100000u 0x100000u 0x200000UL Blocksize.BS_512 true
        let mstr = VhdxTestFunc.GenStructures 0x100000u 0x100000u 0x200000UL Blocksize.BS_512 true
        dstr.BAT.Payloads.[0] <- { dstr.BAT.Payloads.[0] with State = BatEntryStatePB.PayloadFullyPresent }
        mstr.BAT.Payloads.[0] <- { mstr.BAT.Payloads.[0] with State = BatEntryStatePB.PayloadNotPresent }
        dstr.BAT.Payloads.[1] <- { dstr.BAT.Payloads.[1] with State = dstate }
        mstr.BAT.Payloads.[1] <- { mstr.BAT.Payloads.[1] with State = mstate }

        Array.fill dstr.BAT.SectorBitmap.[0].Bitmap 0 255 0uy
        Array.fill dstr.BAT.SectorBitmap.[0].Bitmap 256 512 ( if dSBUsed then 0xFFuy else 0uy )
        Array.fill mstr.BAT.SectorBitmap.[0].Bitmap 0 255 0uy
        Array.fill mstr.BAT.SectorBitmap.[0].Bitmap 256 512 ( if mSBUsed then 0xFFuy else 0uy )

        let updateLbaBuf =
            Array.init 2 ( fun _ -> struct( blkcnt_me.ofUInt64 UInt64.MaxValue, blkcnt_me.ofUInt32 UInt32.MaxValue ) )

        let required, updatedPB, updatedSB, nextLba =
            VhdxMerge.UpdateBATForMergeIntermediate dstr mstr mstr.LastFileSize_AtLoaded blkcnt_me.zero64 updateLbaBuf

        Assert.StrictEqual( 4096UL, blkcnt_me.toUInt64 nextLba )
        Assert.StrictEqual( 1, updatedPB.Count )
        Assert.StrictEqual( 1, updatedSB.Count )

        let struct( start, count ) = updateLbaBuf.[1]
        if copyExpected then
            Assert.StrictEqual( blkcnt_me.ofUInt64 2048UL, start )
            Assert.StrictEqual( blkcnt_me.ofUInt32 2048u, count )
//            Assert.True( blkcnt_me.toUInt32 count > 0u )
        else
            Assert.StrictEqual( blkcnt_me.ofUInt64 UInt64.MaxValue, start )
            Assert.StrictEqual( blkcnt_me.ofUInt32 UInt32.MaxValue, count )

    [<Theory>]
    [<InlineData( 0 )>]
    [<InlineData( 1 )>]
    [<InlineData( 2 )>]
    member _.MergeIntermediate_Fail_001 ( vcnt : int32 ) =
        let structures = Array.zeroCreate< FileAccessor * VhdxStructures > vcnt
        task {
            let! ex =
                Assert.ThrowsAsync<VhdxMediaException>( fun _ ->
                    VhdxMerge.MergeIntermediate structures 1
                )
            Assert.StartsWith( "The VHDX file to be deleted does not exist", ex.Message )
        }

    [<Theory>]
    [<InlineData( -1 )>]
    [<InlineData( 0 )>]
    [<InlineData( 2 )>]
    [<InlineData( 0x7FFFFFFF )>]
    [<InlineData( 0x80000000 )>]
    member _.MergeIntermediate_Fail_002 ( aidx : int32 ) =
        let structures = Array.zeroCreate< FileAccessor * VhdxStructures > 3
        task {
            let! ex =
                Assert.ThrowsAsync<VhdxMediaException>( fun _ ->
                    VhdxMerge.MergeIntermediate structures aidx
                )
            Assert.StartsWith( "Out of range delidx value", ex.Message )
        }

    [<Fact>]
    member _.MergeIntermediate_001 () =
        VhdxTestFunc.CreateManyDifferencingVHDXFileAndTest 0x100000UL Blocksize.BS_512 [| 0x100000u; 0x100000u; 0x100000u; |] ( fun vfa -> task {

            let rfa = vfa.[0]
            let pfa = vfa.[1]
            let cfa = vfa.[2]

            // inject unprocessed log to child VHDX file.
            let! cstr = VhdxReader.ReadVhdx cfa
            do! VhdxCorrupter.Inject cfa [ sec4k_me.ofUInt64( cstr.BAT.BATRegionOffset / 4096UL ) ]
            let! cstr2 = VhdxReader.ReadVhdx cfa
            Assert.NotEmpty cstr2.Log
            let oldSequenceNumber = cstr2.LoadedVarHeader.SequenceNumber
            Assert.StrictEqual( BatEntryStatePB.PayloadNotPresent, cstr2.BAT.Payloads.[0].State )

            // inject unprocessed log to parent VHDX file.
            let! pstr = VhdxReader.ReadVhdx pfa
            do! VhdxCorrupter.Inject pfa [ sec4k_me.ofUInt64( pstr.BAT.BATRegionOffset / 4096UL ) ]
            let! pstr2 = VhdxReader.ReadVhdx pfa
            Assert.NotEmpty pstr2.Log

            let rndFileName = Path.GetTempFileName()
            try
                // Write random numbers to the parent VHDX file.
                GlbFunc.CreateRandomFile rndFileName 0x100000L
                do! VhdxWriter.Write pfa rndFileName blkcnt_me.zero64
                let! pstr3 = VhdxReader.ReadVhdx pfa
                Assert.StrictEqual( BatEntryStatePB.PayloadFullyPresent, pstr3.BAT.Payloads.[0].State )

                let! rstr = VhdxReader.ReadVhdx rfa
                do! VhdxMerge.MergeIntermediate [| ( rfa, rstr ); ( pfa, pstr3 ); ( cfa, cstr2 ) |] 1

                let! cstr3 = VhdxReader.ReadVhdx cfa
                Assert.True cstr3.VDI.HasParent
                Assert.EndsWith( rfa.FileName, cstr3.VDI.ParentLocator.[ "absolute_win32_path" ] )
                Assert.True( cstr3.LoadedVarHeader.SequenceNumber >= oldSequenceNumber + 2UL )

                Assert.StrictEqual( BatEntryStatePB.PayloadFullyPresent, cstr3.BAT.Payloads.[0].State )
                for i = 0 to 255 do
                    Assert.StrictEqual( 0xFFuy, cstr3.BAT.SectorBitmap.[0].Bitmap.[i] )

                let resultData = Array.init 0x100000 ( fun i -> i |> byte )
                do! cfa.ReadArray cstr3.BAT.Payloads.[0].FileOffset resultData
                let rndData = File.ReadAllBytes rndFileName
                Assert.True(( resultData = rndData ))
            finally
                GlbFunc.DeleteFile rndFileName
        } )

    [<Fact>]
    member _.MergeIntermediate_002 () =
        VhdxTestFunc.CreateManyDifferencingVHDXFileAndTest 0x500000UL Blocksize.BS_512 [| 0x100000u; 0x100000u; 0x100000u; |] ( fun vfa -> task {

            let rfa = vfa.[0]
            let pfa = vfa.[1]
            let cfa = vfa.[2]

            let pRndFileName = Path.GetTempFileName()
            let cRndFileName = Path.GetTempFileName()
            try
                GlbFunc.CreateRandomFile pRndFileName 0x500000L
                do! VhdxWriter.Write pfa pRndFileName blkcnt_me.zero64

                GlbFunc.CreateRandomFile cRndFileName 0x500000L
                do! VhdxWriter.Write cfa cRndFileName blkcnt_me.zero64

                let! pstr = VhdxReader.ReadVhdx pfa
                let! cstr = VhdxReader.ReadVhdx cfa

                Array.iteri ( fun idx itr ->
                    cstr.BAT.Payloads.[idx] <- { itr with State = BatEntryStatePB.PayloadPartiallyPresent }
                ) cstr.BAT.Payloads
                Array.fill cstr.BAT.SectorBitmap.[0].Bitmap 0 1280 0xAAuy

                let! rstr = VhdxReader.ReadVhdx rfa
                do! VhdxMerge.MergeIntermediate [| ( rfa, rstr ); ( pfa, pstr ); ( cfa, cstr ) |] 1

                let resultData = Array.zeroCreate<byte> 0x500000
                do! cfa.ReadArray cstr.BAT.Payloads.[0].FileOffset resultData
                let pRndData = File.ReadAllBytes pRndFileName
                let cRndData = File.ReadAllBytes cRndFileName

                for i = 0 to 10239 do
                    let v =
                        if i % 2 = 0 then
                            pRndData
                        else
                            cRndData
                    for j = 0 to 511 do
                        let idx = i * 512 + j
                        Assert.StrictEqual( v.[idx], resultData.[idx] )

            finally
                GlbFunc.DeleteFile pRndFileName
                GlbFunc.DeleteFile cRndFileName
        } )

    static member m_MergeIntermediate_003_data : obj[][] = [|
        [| BatEntryStatePB.PayloadNotPresent;       false; BatEntryStatePB.PayloadNotPresent;       false; 0; BatEntryStatePB.PayloadNotPresent;       0x00uy; |];
        [| BatEntryStatePB.PayloadNotPresent;       false; BatEntryStatePB.PayloadPartiallyPresent; false; 0; BatEntryStatePB.PayloadPartiallyPresent; 0x00uy; |];
        [| BatEntryStatePB.PayloadNotPresent;       false; BatEntryStatePB.PayloadPartiallyPresent; true;  0; BatEntryStatePB.PayloadPartiallyPresent; 0xFFuy; |];
        [| BatEntryStatePB.PayloadNotPresent;       false; BatEntryStatePB.PayloadFullyPresent;     false; 0; BatEntryStatePB.PayloadFullyPresent;     0xFFuy; |];
        [| BatEntryStatePB.PayloadUndefined;        false; BatEntryStatePB.PayloadNotPresent;       false; 0; BatEntryStatePB.PayloadNotPresent;       0x00uy; |];
        [| BatEntryStatePB.PayloadUndefined;        false; BatEntryStatePB.PayloadPartiallyPresent; false; 0; BatEntryStatePB.PayloadPartiallyPresent; 0x00uy; |];
        [| BatEntryStatePB.PayloadUndefined;        false; BatEntryStatePB.PayloadPartiallyPresent; true;  0; BatEntryStatePB.PayloadPartiallyPresent; 0xFFuy; |];
        [| BatEntryStatePB.PayloadUndefined;        false; BatEntryStatePB.PayloadFullyPresent;     false; 0; BatEntryStatePB.PayloadFullyPresent;     0xFFuy; |];
        [| BatEntryStatePB.PayloadUnapped;          false; BatEntryStatePB.PayloadNotPresent;       false; 0; BatEntryStatePB.PayloadNotPresent;       0x00uy; |];
        [| BatEntryStatePB.PayloadUnapped;          false; BatEntryStatePB.PayloadPartiallyPresent; false; 0; BatEntryStatePB.PayloadPartiallyPresent; 0x00uy; |];
        [| BatEntryStatePB.PayloadUnapped;          false; BatEntryStatePB.PayloadPartiallyPresent; true;  0; BatEntryStatePB.PayloadPartiallyPresent; 0xFFuy; |];
        [| BatEntryStatePB.PayloadUnapped;          false; BatEntryStatePB.PayloadFullyPresent;     false; 0; BatEntryStatePB.PayloadFullyPresent;     0xFFuy; |];
        [| BatEntryStatePB.PayloadZero;             false; BatEntryStatePB.PayloadNotPresent;       false; 2; BatEntryStatePB.PayloadFullyPresent;     0xFFuy; |];
        [| BatEntryStatePB.PayloadZero;             false; BatEntryStatePB.PayloadUndefined;        false; 2; BatEntryStatePB.PayloadFullyPresent;     0xFFuy; |];
        [| BatEntryStatePB.PayloadZero;             false; BatEntryStatePB.PayloadUnapped;          false; 2; BatEntryStatePB.PayloadFullyPresent;     0xFFuy; |];
        [| BatEntryStatePB.PayloadZero;             false; BatEntryStatePB.PayloadZero;             false; 0; BatEntryStatePB.PayloadZero;             0xFFuy; |];
        [| BatEntryStatePB.PayloadZero;             false; BatEntryStatePB.PayloadPartiallyPresent; false; 2; BatEntryStatePB.PayloadFullyPresent;     0xFFuy; |];
        [| BatEntryStatePB.PayloadZero;             false; BatEntryStatePB.PayloadPartiallyPresent; true;  0; BatEntryStatePB.PayloadPartiallyPresent; 0xFFuy; |];
        [| BatEntryStatePB.PayloadZero;             false; BatEntryStatePB.PayloadFullyPresent;     false; 0; BatEntryStatePB.PayloadFullyPresent;     0xFFuy; |];
        [| BatEntryStatePB.PayloadFullyPresent;     false; BatEntryStatePB.PayloadNotPresent;       false; 1; BatEntryStatePB.PayloadFullyPresent;     0xFFuy; |];
        [| BatEntryStatePB.PayloadFullyPresent;     false; BatEntryStatePB.PayloadUndefined;        false; 1; BatEntryStatePB.PayloadFullyPresent;     0xFFuy; |];
        [| BatEntryStatePB.PayloadFullyPresent;     false; BatEntryStatePB.PayloadUnapped;          false; 1; BatEntryStatePB.PayloadFullyPresent;     0xFFuy; |];
        [| BatEntryStatePB.PayloadFullyPresent;     false; BatEntryStatePB.PayloadZero;             false; 0; BatEntryStatePB.PayloadZero;             0xFFuy; |];
        [| BatEntryStatePB.PayloadFullyPresent;     false; BatEntryStatePB.PayloadPartiallyPresent; false; 1; BatEntryStatePB.PayloadFullyPresent;     0xFFuy; |];
        [| BatEntryStatePB.PayloadFullyPresent;     false; BatEntryStatePB.PayloadPartiallyPresent; true;  0; BatEntryStatePB.PayloadPartiallyPresent; 0xFFuy; |];
        [| BatEntryStatePB.PayloadFullyPresent;     false; BatEntryStatePB.PayloadFullyPresent;     false; 0; BatEntryStatePB.PayloadFullyPresent;     0xFFuy; |];
        [| BatEntryStatePB.PayloadPartiallyPresent; false; BatEntryStatePB.PayloadNotPresent;       false; 0; BatEntryStatePB.PayloadNotPresent;       0x00uy; |];
        [| BatEntryStatePB.PayloadPartiallyPresent; false; BatEntryStatePB.PayloadUndefined;        false; 0; BatEntryStatePB.PayloadUndefined;        0x00uy; |];
        [| BatEntryStatePB.PayloadPartiallyPresent; false; BatEntryStatePB.PayloadUnapped;          false; 0; BatEntryStatePB.PayloadUnapped;          0x00uy; |];
        [| BatEntryStatePB.PayloadPartiallyPresent; false; BatEntryStatePB.PayloadZero;             false; 0; BatEntryStatePB.PayloadZero;             0xFFuy; |];
        [| BatEntryStatePB.PayloadPartiallyPresent; false; BatEntryStatePB.PayloadPartiallyPresent; false; 0; BatEntryStatePB.PayloadPartiallyPresent; 0x00uy; |];
        [| BatEntryStatePB.PayloadPartiallyPresent; false; BatEntryStatePB.PayloadPartiallyPresent; true;  0; BatEntryStatePB.PayloadPartiallyPresent; 0xFFuy; |];
        [| BatEntryStatePB.PayloadPartiallyPresent; false; BatEntryStatePB.PayloadFullyPresent;     false; 0; BatEntryStatePB.PayloadFullyPresent;     0xFFuy; |];
        [| BatEntryStatePB.PayloadPartiallyPresent; true;  BatEntryStatePB.PayloadNotPresent;       false; 1; BatEntryStatePB.PayloadFullyPresent;     0xFFuy; |];
        [| BatEntryStatePB.PayloadPartiallyPresent; true;  BatEntryStatePB.PayloadUndefined;        false; 1; BatEntryStatePB.PayloadFullyPresent;     0xFFuy; |];
        [| BatEntryStatePB.PayloadPartiallyPresent; true;  BatEntryStatePB.PayloadUnapped;          false; 1; BatEntryStatePB.PayloadFullyPresent;     0xFFuy; |];
        [| BatEntryStatePB.PayloadPartiallyPresent; true;  BatEntryStatePB.PayloadZero;             false; 0; BatEntryStatePB.PayloadZero;             0xFFuy; |];
        [| BatEntryStatePB.PayloadPartiallyPresent; true;  BatEntryStatePB.PayloadPartiallyPresent; false; 1; BatEntryStatePB.PayloadFullyPresent;     0xFFuy; |];
        [| BatEntryStatePB.PayloadPartiallyPresent; true;  BatEntryStatePB.PayloadPartiallyPresent; true;  0; BatEntryStatePB.PayloadPartiallyPresent; 0xFFuy; |];
        [| BatEntryStatePB.PayloadPartiallyPresent; true;  BatEntryStatePB.PayloadFullyPresent;     false; 0; BatEntryStatePB.PayloadFullyPresent;     0xFFuy; |];
    |]

    [<Theory>]
    [<MemberData( "m_MergeIntermediate_003_data" )>]
    member _.MergeIntermediate_003 ( parentState : BatEntryStatePB ) ( pused : bool ) ( childState : BatEntryStatePB ) ( cused : bool ) ( expr : int ) ( expstat : BatEntryStatePB ) ( expbmp : byte ) =

        VhdxTestFunc.CreateManyDifferencingVHDXFileAndTest 0x100000UL Blocksize.BS_512 [| 0x100000u; 0x100000u; 0x100000u; |] ( fun vfa -> task {
            let rfa = vfa.[0]
            let pfa = vfa.[1]
            let cfa = vfa.[2]

            let pRndFileName = Path.GetTempFileName()
            let cRndFileName = Path.GetTempFileName()
            try
                GlbFunc.CreateRandomFile pRndFileName 0x100000L
                do! VhdxWriter.Write pfa pRndFileName blkcnt_me.zero64

                // Update the payload of the parent file.
                let! pstr = VhdxReader.ReadVhdx pfa
                pstr.BAT.Payloads.[0] <- { pstr.BAT.Payloads.[0] with State = parentState }
                let bv1 =
                    match parentState with
                    | BatEntryStatePB.PayloadNotPresent
                    | BatEntryStatePB.PayloadUndefined
                    | BatEntryStatePB.PayloadUnapped ->
                        0uy
                    | BatEntryStatePB.PayloadZero
                    | BatEntryStatePB.PayloadFullyPresent ->
                        0xFFuy
                    | BatEntryStatePB.PayloadPartiallyPresent ->
                        if pused then 0xFFuy else 0x00uy
                Array.fill pstr.BAT.SectorBitmap.[0].Bitmap 0 256 bv1

                GlbFunc.CreateRandomFile cRndFileName 0x100000L
                do! VhdxWriter.Write cfa cRndFileName blkcnt_me.zero64

                // Update the payload and bitmap of the child file.
                let! cstr = VhdxReader.ReadVhdx cfa
                cstr.BAT.Payloads.[0] <- { cstr.BAT.Payloads.[0] with State = childState }
                let bv2 =
                    match childState with
                    | BatEntryStatePB.PayloadNotPresent
                    | BatEntryStatePB.PayloadUndefined
                    | BatEntryStatePB.PayloadUnapped ->
                        0uy
                    | BatEntryStatePB.PayloadZero
                    | BatEntryStatePB.PayloadFullyPresent ->
                        0xFFuy
                    | BatEntryStatePB.PayloadPartiallyPresent ->
                        if cused then 0xFFuy else 0x00uy
                Array.fill cstr.BAT.SectorBitmap.[0].Bitmap 0 256 bv2

                // Write updated BAT and bitmap to the file.
                let bmp4ksec = cstr.BAT.SectorBitmap.[0].FileOffset / 4096UL |> sec4k_me.ofUInt64
                let! _ = VhdxWriter.WriteUpdatedSB cfa cstr cstr.LoadedVarHeader [| struct( bmp4ksec, ArraySegment( cstr.BAT.SectorBitmap.[0].Bitmap, 0, 4096 ) ) |]
                let! _ = VhdxWriter.WriteUpdatedBAT cfa cstr cstr.LoadedVarHeader [| sec4k_me.ofUInt64( cstr.BAT.BATRegionOffset / 4096UL ) |] cfa.FileSize

                let! rstr = VhdxReader.ReadVhdx rfa
                do! VhdxMerge.MergeIntermediate [| ( rfa, rstr ); ( pfa, pstr ); ( cfa, cstr ) |] 1

                let resultData = Array.zeroCreate<byte> 0x100000
                let! cstr2 = VhdxReader.ReadVhdx cfa
                do! cfa.ReadArray cstr.BAT.Payloads.[0].FileOffset resultData   // If the payload is NotPresent, the file offset cannot be obtained, so the old cstr is referenced.
                let rndData =
                    match expr with
                    | 0 ->  // The child data is not updated.
                        File.ReadAllBytes cRndFileName
                    | 1 ->  // The parent's data is written into the child.
                        File.ReadAllBytes pRndFileName
                    | _ ->  // zero-cleared
                        Array.zeroCreate<byte> 0x100000
                Assert.True(( resultData = rndData ))

                Assert.StrictEqual( expstat, cstr2.BAT.Payloads.[0].State )
                Assert.StrictEqual( BatEntryStateSB.SectorBitmapPresent, cstr2.BAT.SectorBitmap.[0].SBState )

                for i = 0 to 255 do
                    Assert.StrictEqual( expbmp, cstr2.BAT.SectorBitmap.[0].Bitmap.[i] )

                Assert.NotStrictEqual( cstr.LoadedVarHeader.FileWriteGuid, cstr2.LoadedVarHeader.FileWriteGuid )
                Assert.NotStrictEqual( cstr.LoadedVarHeader.DataWriteGuid, cstr2.LoadedVarHeader.DataWriteGuid )
                Assert.StrictEqual( Guid(), cstr2.LoadedVarHeader.LogGuid )
                Assert.EndsWith( rfa.FileName, cstr2.VDI.ParentLocator.[ "absolute_win32_path" ] )
                Assert.True cstr2.VDI.HasParent

            finally
                GlbFunc.DeleteFile pRndFileName
                GlbFunc.DeleteFile cRndFileName
        } )

    static member m_MergeIntermediate_004_data : obj[][] = [|
        [| BatEntryStatePB.PayloadNotPresent;       0xA5uy; 0; 0xFFuy; |];
        [| BatEntryStatePB.PayloadUndefined;        0xA5uy; 0; 0xFFuy; |];
        [| BatEntryStatePB.PayloadUnapped;          0xA5uy; 0; 0xFFuy; |];
        [| BatEntryStatePB.PayloadZero;             0xA5uy; 1; 0xFFuy; |];
        [| BatEntryStatePB.PayloadFullyPresent;     0xA5uy; 1; 0xFFuy; |];
        [| BatEntryStatePB.PayloadPartiallyPresent; 0x00uy; 0; 0xFFuy; |];
        [| BatEntryStatePB.PayloadPartiallyPresent; 0xFFuy; 1; 0xFFuy; |];
    |]

    [<Theory>]
    [<MemberData( "m_MergeIntermediate_004_data" )>]
    member _.MergeIntermediate_004 ( childState : BatEntryStatePB ) ( childsb : byte ) ( expdata : int32 ) ( expsb : byte ) =

        VhdxTestFunc.CreateManyDifferencingVHDXFileAndTest 0x100000UL Blocksize.BS_512 [| 0x100000u; 0x100000u; 0x100000u; |] ( fun vfa -> task {
            let rfa = vfa.[0]
            let pfa = vfa.[1]
            let cfa = vfa.[2]

            let pRndFileName = Path.GetTempFileName()
            let cRndFileName = Path.GetTempFileName()
            try
                // Write random numbers to the child VHDX file.
                GlbFunc.CreateRandomFile cRndFileName 0x100000L
                do! VhdxWriter.Write cfa cRndFileName blkcnt_me.zero64

                // Update the pyalod status and sector bitmap value.
                let! cstr = VhdxReader.ReadVhdx cfa
                cstr.BAT.Payloads.[0] <- { cstr.BAT.Payloads.[0] with State = childState }
                Array.fill cstr.BAT.SectorBitmap.[0].Bitmap 0 256 childsb
                let bmp4ksec = cstr.BAT.SectorBitmap.[0].FileOffset / 4096UL |> sec4k_me.ofUInt64
                let! _ = VhdxWriter.WriteUpdatedSB cfa cstr cstr.LoadedVarHeader [| struct( bmp4ksec, ArraySegment( cstr.BAT.SectorBitmap.[0].Bitmap, 0, 4096 ) ) |]
                let! _ = VhdxWriter.WriteUpdatedBAT cfa cstr cstr.LoadedVarHeader [| sec4k_me.ofUInt64( cstr.BAT.BATRegionOffset / 4096UL ) |] cfa.FileSize

                // Write random numbers to the parent VHDX file.
                GlbFunc.CreateRandomFile pRndFileName 0x100000L
                do! VhdxWriter.Write pfa pRndFileName blkcnt_me.zero64
                let! pstr1 = VhdxReader.ReadVhdx pfa
                Assert.StrictEqual( BatEntryStatePB.PayloadFullyPresent, pstr1.BAT.Payloads.[0].State )

                let! rstr = VhdxReader.ReadVhdx rfa
                let! pstr2 = VhdxReader.ReadVhdx pfa
                let! cstr2 = VhdxReader.ReadVhdx cfa
                do! VhdxMerge.MergeIntermediate [| ( rfa, rstr ); ( pfa, pstr2 ); ( cfa, cstr2 ) |] 1

                let resultData = Array.init 0x100000 ( fun i -> 0uy )
                do! cfa.ReadArray cstr.BAT.Payloads.[0].FileOffset resultData   // If the payload is NotPresent, the file offset cannot be obtained, so the old cstr is referenced.
                let expData =
                    match expdata with
                    | 0 ->
                        File.ReadAllBytes pRndFileName
                    | 1 ->
                        File.ReadAllBytes cRndFileName
                    | _ ->
                        Array.zeroCreate<byte> 0x100000
                Assert.True(( expData = resultData ))

                let! cstr3 = VhdxReader.ReadVhdx cfa
                for i = 0 to 255 do
                    Assert.StrictEqual( expsb, cstr3.BAT.SectorBitmap.[0].Bitmap.[i] )

            finally
                GlbFunc.DeleteFile pRndFileName
                GlbFunc.DeleteFile cRndFileName
        } )

    [<Fact>]
    member _.Merge_Fail_001 () =
        VhdxTestFunc.CreateDynamicVHDXFileAndTest ( fun fa -> task {
            let! r = Assert.ThrowsAsync<VhdxMediaException>( fun _ -> task {
                do! VhdxMerge.Merge fa 0
            } )
            Assert.StartsWith( "There are no VHDX files to merge", r.Message )
        } )

    [<Theory>]
    [<InlineData( -1, "The index of the VHDX file to be merged is out of range" )>]
    [<InlineData( 1, "Leaf nodes cannot be deleted" )>]
    [<InlineData( 2, "The index of the VHDX file to be merged is out of range" )>]
    member _.Merge_Fail_002 ( idx : int32 ) ( expmsg : string ) =
        VhdxTestFunc.CreateDifferencingVHDXFileAndTest 0x100000UL Blocksize.BS_512 0x100000u 0x100000u ( fun pfa cfa -> task {
            let! r = Assert.ThrowsAsync<VhdxMediaException>( fun _ -> task {
                do! VhdxMerge.Merge cfa idx
            } )
            Assert.StartsWith( expmsg, r.Message )
        } )

    [<Fact>]
    member _.Merge_001 () =
        task {
            let rVhdxFileName = Path.GetTempFileName()
            let rRndFileName = Path.GetTempFileName()
            let pVhdxFileName = Path.GetTempFileName()
            let pRndFileName = Path.GetTempFileName()
            let cVhdxFileName = Path.GetTempFileName()
            let cRndFileName = Path.GetTempFileName()

            let rfa = FileAccessor( rVhdxFileName, 1u, false )
            let pfa = FileAccessor( pVhdxFileName, 1u, false )
            let cfa = FileAccessor( cVhdxFileName, 1u, false )

            do! VhdxCreator.Create None rfa 0x100000u 0x100000u false 0x300000UL Blocksize.BS_512
            GlbFunc.CreateRandomFile rRndFileName 0x100000L
            do! VhdxWriter.Write rfa rRndFileName blkcnt_me.zero64

            do! VhdxCreator.Create ( Some rfa ) pfa 0x100000u 0x100000u false 0x300000UL Blocksize.BS_512
            GlbFunc.CreateRandomFile pRndFileName 0x100000L
            do! VhdxWriter.Write pfa pRndFileName ( blkcnt_me.ofUInt64 ( 0x100000UL / 512UL ) )

            do! VhdxCreator.Create ( Some pfa ) cfa 0x100000u 0x100000u false 0x300000UL Blocksize.BS_512
            GlbFunc.CreateRandomFile cRndFileName 0x100000L
            do! VhdxWriter.Write cfa cRndFileName ( blkcnt_me.ofUInt64 ( 0x200000UL / 512UL ) )

            rfa.Close()
            pfa.Close()

            do! VhdxMerge.Merge cfa 0

            Assert.False ( File.Exists rVhdxFileName )
            Assert.True ( File.Exists pVhdxFileName )
            Assert.True ( File.Exists cVhdxFileName )

            let pfa2 = FileAccessor( pVhdxFileName, 1u, false )
            let! pStr = VhdxReader.ReadVhdx pfa2
            let rWoteData = File.ReadAllBytes rRndFileName
            let pWoteData = File.ReadAllBytes pRndFileName
            let pResult1 = Array.zeroCreate<byte> 0x100000
            let pResult2 = Array.zeroCreate<byte> 0x100000
            do! pfa2.ReadArray ( pStr.BAT.Payloads.[0].FileOffset ) pResult1
            do! pfa2.ReadArray ( pStr.BAT.Payloads.[1].FileOffset ) pResult2
            pfa2.Close()

            Assert.True(( pResult1 = rWoteData ))
            Assert.True(( pResult2 = pWoteData ))

            Assert.False pStr.VDI.HasParent
            Assert.Empty pStr.VDI.ParentLocator

            GlbFunc.DeleteFile rVhdxFileName
            GlbFunc.DeleteFile rRndFileName
            GlbFunc.DeleteFile pVhdxFileName
            GlbFunc.DeleteFile pRndFileName
            GlbFunc.DeleteFile cVhdxFileName
            GlbFunc.DeleteFile cRndFileName
        }

    [<Fact>]
    member _.Merge_002 () =
        task {
            let rVhdxFileName = Path.GetTempFileName()
            let rRndFileName = Path.GetTempFileName()
            let pVhdxFileName = Path.GetTempFileName()
            let pRndFileName = Path.GetTempFileName()
            let cVhdxFileName = Path.GetTempFileName()
            let cRndFileName = Path.GetTempFileName()

            let rfa = FileAccessor( rVhdxFileName, 1u, false )
            let pfa = FileAccessor( pVhdxFileName, 1u, false )
            let cfa = FileAccessor( cVhdxFileName, 1u, false )

            do! VhdxCreator.Create None rfa 0x100000u 0x100000u false 0x300000UL Blocksize.BS_512
            GlbFunc.CreateRandomFile rRndFileName 0x100000L
            do! VhdxWriter.Write rfa rRndFileName blkcnt_me.zero64

            do! VhdxCreator.Create ( Some rfa ) pfa 0x100000u 0x100000u false 0x300000UL Blocksize.BS_512
            GlbFunc.CreateRandomFile pRndFileName 0x100000L
            do! VhdxWriter.Write pfa pRndFileName ( blkcnt_me.ofUInt64 ( 0x100000UL / 512UL ) )

            do! VhdxCreator.Create ( Some pfa ) cfa 0x100000u 0x100000u false 0x300000UL Blocksize.BS_512
            GlbFunc.CreateRandomFile cRndFileName 0x100000L
            do! VhdxWriter.Write cfa cRndFileName ( blkcnt_me.ofUInt64 ( 0x200000UL / 512UL ) )

            rfa.Close()
            pfa.Close()

            do! VhdxMerge.Merge cfa 1

            Assert.True ( File.Exists rVhdxFileName )
            Assert.False ( File.Exists pVhdxFileName )
            Assert.True ( File.Exists cVhdxFileName )

            let cfa2 = FileAccessor( cVhdxFileName, 1u, false )
            let! cStr = VhdxReader.ReadVhdx cfa2
            let pWoteData = File.ReadAllBytes pRndFileName
            let cWoteData = File.ReadAllBytes cRndFileName
            let cResult1 = Array.zeroCreate<byte> 0x100000
            let cResult2 = Array.zeroCreate<byte> 0x100000
            do! cfa2.ReadArray ( cStr.BAT.Payloads.[1].FileOffset ) cResult1
            do! cfa2.ReadArray ( cStr.BAT.Payloads.[2].FileOffset ) cResult2
            cfa2.Close()

            Assert.True(( cResult1 = pWoteData ))
            Assert.True(( cResult2 = cWoteData ))

            Assert.True cStr.VDI.HasParent
            Assert.EndsWith( rfa.FileName, cStr.VDI.ParentLocator.["absolute_win32_path"] )

            GlbFunc.DeleteFile rVhdxFileName
            GlbFunc.DeleteFile rRndFileName
            GlbFunc.DeleteFile pVhdxFileName
            GlbFunc.DeleteFile pRndFileName
            GlbFunc.DeleteFile cVhdxFileName
            GlbFunc.DeleteFile cRndFileName
        }
