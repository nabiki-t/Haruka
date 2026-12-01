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

type VhdxMerge2_Test () =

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
