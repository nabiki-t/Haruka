//=============================================================================
// Haruka Software Storage.
// VhdxToRawTest2.fs : Test cases for VhdxMerge class.
//

//=============================================================================
// Namespace declaration

namespace Haruka.Test.UT.VHDXMedia

//=============================================================================
// Import declaration

open System
open System.IO
open System.Text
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

type VhdxToRaw_Test2 () =

    [<Fact>]
    member _.CompareVHDX_RAW_Fail_001 () =
        task {
            let fname = Path.GetTempFileName()
            let missingRawfname = Path.GetTempFileName()
            let fa = FileAccessor( fname, 1u, false )
            try
                do! VhdxCreator.Create None fa 0x100000u 0x100000u false 0x100000UL Blocksize.BS_512
                GlbFunc.DeleteFile missingRawfname
                let! ex =
                    Assert.ThrowsAsync<FileNotFoundException>( fun () ->
                        VhdxToRaw.CompareVHDX_RAW fa missingRawfname
                    )
                Assert.Equal( missingRawfname, ex.FileName )
            finally
                fa.Close()
                GlbFunc.DeleteFile fname
                GlbFunc.DeleteFile missingRawfname
        }

    [<Fact>]
    member _.CompareVHDX_RAW_Fail_002 () =
        task {
            let fname = Path.GetTempFileName()
            let rawfname = Path.GetTempFileName()
            let fa = FileAccessor( fname, 1u, false )
            try
                let! ex =
                    Assert.ThrowsAsync<VhdxMediaException>( fun () ->
                        VhdxToRaw.CompareVHDX_RAW fa rawfname
                    )
                Assert.StartsWith( "The VHDX file is too small", ex.Message )
            finally
                fa.Close()
                GlbFunc.DeleteFile fname
                GlbFunc.DeleteFile rawfname
        }

    [<Theory>]
    [<InlineData( 0xFFFFFL )>]
    [<InlineData( 0x100001L )>]
    member _.CompareVHDX_RAW_001 ( rawLength : int64 ) =
        task {
            let fname = Path.GetTempFileName()
            let rawfname = Path.GetTempFileName()
            let fa = FileAccessor( fname, 1u, false )
            try
                do! VhdxCreator.Create None fa 0x100000u 0x100000u false 0x100000UL Blocksize.BS_512

                use rawf = File.Open( rawfname, FileMode.Open, FileAccess.ReadWrite )
                rawf.SetLength rawLength
                rawf.Close()

                let! result = VhdxToRaw.CompareVHDX_RAW fa rawfname
                Assert.False result
            finally
                fa.Close()
                GlbFunc.DeleteFile fname
                GlbFunc.DeleteFile rawfname
        }

    static member m_CompareVHDX_RAW_002_data : obj[][] = [|
        [| Blocksize.BS_512; |]
        [| Blocksize.BS_4096; |]
    |]

    [<Theory>]
    [<MemberData( "m_CompareVHDX_RAW_002_data" )>]
    member _.CompareVHDX_RAW_002 ( bs : Blocksize ) =
        task {
            let fname = Path.GetTempFileName()
            let rawfname = Path.GetTempFileName()
            let fa = FileAccessor( fname, 1u, false )
            try
                do! VhdxCreator.Create None fa 0x100000u 0x100000u false 0x100000UL bs
                GlbFunc.CreateRandomFile rawfname 0x100000L
                do! VhdxWriter.Write fa rawfname blkcnt_me.zero64
                let! result = VhdxToRaw.CompareVHDX_RAW fa rawfname
                Assert.True result
            finally
                fa.Close()
                GlbFunc.DeleteFile fname
                GlbFunc.DeleteFile rawfname
        }

    [<Fact>]
    member _.CompareVHDX_RAW_003 () =
        task {
            let fname = Path.GetTempFileName()
            let rawfname = Path.GetTempFileName()
            let fa = FileAccessor( fname, 1u, false )
            try
                do! VhdxCreator.Create None fa 0x100000u 0x100000u false 0x100000UL Blocksize.BS_512
                GlbFunc.CreateRandomFile rawfname 0x100000L
                do! VhdxWriter.Write fa rawfname blkcnt_me.zero64

                use rawf = File.Open( rawfname, FileMode.Open, FileAccess.ReadWrite )
                rawf.Seek( -1L, SeekOrigin.End ) |> ignore
                let wb = rawf.ReadByte() |> byte
                rawf.Seek( -1L, SeekOrigin.End ) |> ignore
                rawf.WriteByte ( wb + 1uy )
                rawf.Close()

                let! result = VhdxToRaw.CompareVHDX_RAW fa rawfname
                Assert.False result
            finally
                fa.Close()
                GlbFunc.DeleteFile fname
                GlbFunc.DeleteFile rawfname
        }

    [<Fact>]
    member _.CompareVHDX_RAW_004 () =
        task {
            let fname = Path.GetTempFileName()
            let rawfname = Path.GetTempFileName()
            let fa = FileAccessor( fname, 1u, false )
            try
                do! VhdxCreator.Create None fa 0x100000u 0x100000u false 0x100000UL Blocksize.BS_512
                let rawData = Array.zeroCreate<byte> 0x100000
                File.WriteAllBytes( rawfname, rawData )
                let! result = VhdxToRaw.CompareVHDX_RAW fa rawfname
                Assert.True result
            finally
                fa.Close()
                GlbFunc.DeleteFile fname
                GlbFunc.DeleteFile rawfname
        }

    [<Fact>]
    member _.CompareVHDX_RAW_005 () =
        task {
            let fname = Path.GetTempFileName()
            let rawfname = Path.GetTempFileName()
            let fa = FileAccessor( fname, 1u, false )
            try
                do! VhdxCreator.Create None fa 0x100000u 0x100000u false 0x100000UL Blocksize.BS_512
                GlbFunc.CreateRandomFile rawfname 0x100000L
                let! result = VhdxToRaw.CompareVHDX_RAW fa rawfname
                Assert.False result
            finally
                fa.Close()
                GlbFunc.DeleteFile fname
                GlbFunc.DeleteFile rawfname
        }

    static member m_CompareVHDX_RAW_006_data : obj[][] = [|
        [| BatEntryStatePB.PayloadNotPresent;       false; 0; |]
        [| BatEntryStatePB.PayloadUndefined;        false; 2; |]
        [| BatEntryStatePB.PayloadZero;             false; 2; |]
        [| BatEntryStatePB.PayloadUnapped;          false; 2; |]
        [| BatEntryStatePB.PayloadFullyPresent;     false; 1; |]
        [| BatEntryStatePB.PayloadPartiallyPresent; false; 0; |]
        [| BatEntryStatePB.PayloadPartiallyPresent; true;  1; |]
    |]

    [<Theory>]
    [<MemberData( "m_CompareVHDX_RAW_006_data" )>]
    member _.CompareVHDX_RAW_006 ( payloadState : BatEntryStatePB ) ( bitmapUsed : bool ) ( expectedSource : int ) =
        task {
            let parentVhdxfname = Path.GetTempFileName()
            let childVhdxfname = Path.GetTempFileName()
            let parentRawfname = Path.GetTempFileName()
            let childRawfname = Path.GetTempFileName()
            let rawfname = Path.GetTempFileName()
            let pfa = FileAccessor( parentVhdxfname, 1u, false )
            let cfa = FileAccessor( childVhdxfname, 1u, false )
            try
                // Create the parent VHDX file
                do! VhdxCreator.Create None pfa 0x100000u 0x100000u false 0x100000UL Blocksize.BS_512
                let parentData = Array.init 0x100000 ( fun i -> if i % 2 = 0 then 0x33uy else 0x34uy )
                File.WriteAllBytes( parentRawfname, parentData )
                do! VhdxWriter.Write pfa parentRawfname blkcnt_me.zero64

                // Create the child VHDX file.
                do! VhdxCreator.Create ( Some pfa ) cfa 0x100000u 0x100000u false 0x100000UL Blocksize.BS_512
                let childData = Array.init 0x100000 ( fun i -> if i % 2 = 0 then 0xC3uy else 0xC4uy )
                File.WriteAllBytes( childRawfname, childData )
                do! VhdxWriter.Write cfa childRawfname blkcnt_me.zero64

                // Update payload status of the child VHDX file.
                let! cstr = VhdxReader.ReadVhdx cfa
                cstr.BAT.Payloads.[0] <- { cstr.BAT.Payloads.[0] with State = payloadState }
                let! cVerHd1 = VhdxWriter.WriteUpdatedBAT cfa cstr cstr.LoadedVarHeader [| sec4k_me.ofUInt64( cstr.BAT.BATRegionOffset / 4096UL ) |] cfa.FileSize

                if payloadState = BatEntryStatePB.PayloadPartiallyPresent then
                    let sbv = if bitmapUsed then 0xFFuy else 0x00uy
                    Array.fill cstr.BAT.SectorBitmap.[0].Bitmap 0 cstr.BAT.SectorBitmap.[0].Bitmap.Length sbv
                    let bmp4ksec = cstr.BAT.SectorBitmap.[0].FileOffset / 4096UL |> sec4k_me.ofUInt64
                    let! _ = VhdxWriter.WriteUpdatedSB cfa cstr cVerHd1 [| struct( bmp4ksec, ArraySegment( cstr.BAT.SectorBitmap.[0].Bitmap, 0, 4096 ) ) |]
                    ()

                let expectedData =
                    match expectedSource with
                    | 0 -> parentData
                    | 1 -> childData
                    | _ -> Array.zeroCreate<byte> 0x100000
                File.WriteAllBytes( rawfname, expectedData )

                pfa.Close()
                let! result = VhdxToRaw.CompareVHDX_RAW cfa rawfname
                Assert.True result
            finally
                pfa.Close()
                cfa.Close()
                GlbFunc.DeleteFile parentVhdxfname
                GlbFunc.DeleteFile childVhdxfname
                GlbFunc.DeleteFile parentRawfname
                GlbFunc.DeleteFile childRawfname
                GlbFunc.DeleteFile rawfname
        }

    static member m_CompareVHDX_VHDX_Fail_001_data : obj[][] = [|
        [| Blocksize.BS_512;  Blocksize.BS_4096; |]
        [| Blocksize.BS_4096; Blocksize.BS_512;  |]
    |]

    [<Theory>]
    [<MemberData( "m_CompareVHDX_VHDX_Fail_001_data" )>]
    member _.CompareVHDX_VHDX_Fail_001 ( blkSize1 : Blocksize ) ( blkSize2 : Blocksize ) =
        let testcase ( fa1 : FileAccessor ) ( fa2 : FileAccessor ) : Task = task {
            let! result = VhdxToRaw.CompareVHDX_VHDX fa1 fa2
            Assert.False result
        }
        VhdxTestFunc.CreateTwoDynamicVHDXFileAndTest 0x100000u 0x100000UL blkSize1 0x100000u 0x100000UL blkSize2 testcase

    [<Fact>]
    member _.CompareVHDX_VHDX_Fail_002 () =
        let testcase ( fa1 : FileAccessor ) ( fa2 : FileAccessor ) : Task = task {
            let! result = VhdxToRaw.CompareVHDX_VHDX fa1 fa2
            Assert.False result
        }
        VhdxTestFunc.CreateTwoDynamicVHDXFileAndTest 0x100000u 0x100000UL Blocksize.BS_512 0x100000u 0x200000UL Blocksize.BS_512 testcase

    static member m_CompareVHDX_VHDX_001_data : obj[][] = [|
        [| Blocksize.BS_512; |]
        [| Blocksize.BS_4096; |]
    |]

    [<Theory>]
    [<MemberData( "m_CompareVHDX_VHDX_001_data" )>]
    member _.CompareVHDX_VHDX_001 ( blkSize : Blocksize ) =
        let testcase ( fa1 : FileAccessor ) ( fa2 : FileAccessor ) : Task = task {
            let! result = VhdxToRaw.CompareVHDX_VHDX fa1 fa2
            Assert.True result
        }
        VhdxTestFunc.CreateTwoDynamicVHDXFileAndTest 0x100000u 0x100000UL blkSize 0x100000u 0x100000UL blkSize testcase

    [<Fact>]
    member _.CompareVHDX_VHDX_002 () =
        let testcase ( fa1 : FileAccessor ) ( fa2 : FileAccessor ) : Task = task {
            let rawfname1 = Path.GetTempFileName()
            let rawfname2 = Path.GetTempFileName()
            try
                GlbFunc.CreateRandomFile rawfname1 0x100000L
                GlbFunc.CreateRandomFile rawfname2 0x100000L
                do! VhdxWriter.Write fa1 rawfname1 blkcnt_me.zero64
                do! VhdxWriter.Write fa2 rawfname2 blkcnt_me.zero64
                let! result = VhdxToRaw.CompareVHDX_VHDX fa1 fa2
                Assert.False result
            finally
                GlbFunc.DeleteFile rawfname1
                GlbFunc.DeleteFile rawfname2
        }
        VhdxTestFunc.CreateTwoDynamicVHDXFileAndTest 0x100000u 0x100000UL Blocksize.BS_512 0x100000u 0x100000UL Blocksize.BS_512 testcase

    [<Fact>]
    member _.CompareVHDX_VHDX_005 () =
        let testcase ( fa1 : FileAccessor ) ( fa2 : FileAccessor ) : Task = task {
            let rawfname = Path.GetTempFileName()
            try
                GlbFunc.CreateRandomFile rawfname 0x100000L
                do! VhdxWriter.Write fa1 rawfname blkcnt_me.zero64
                do! VhdxWriter.Write fa2 rawfname blkcnt_me.zero64
                let! result = VhdxToRaw.CompareVHDX_VHDX fa1 fa2
                Assert.True result
            finally
                GlbFunc.DeleteFile rawfname
        }
        VhdxTestFunc.CreateTwoDynamicVHDXFileAndTest 0x100000u 0x100000UL Blocksize.BS_512 0x100000u 0x100000UL Blocksize.BS_512 testcase

    [<Theory>]
    [<InlineData( true )>]
    [<InlineData( false )>]
    member _.CompareVHDX_VHDX_006 ( file1HasData : bool ) =
        let testcase ( fa1 : FileAccessor ) ( fa2 : FileAccessor ) : Task = task {
            let rawfname = Path.GetTempFileName()
            try
                GlbFunc.CreateRandomFile rawfname 0x100000L
                if file1HasData then
                    do! VhdxWriter.Write fa1 rawfname blkcnt_me.zero64
                else
                    do! VhdxWriter.Write fa2 rawfname blkcnt_me.zero64
                let! result = VhdxToRaw.CompareVHDX_VHDX fa1 fa2
                Assert.False result
            finally
                GlbFunc.DeleteFile rawfname
        }
        VhdxTestFunc.CreateTwoDynamicVHDXFileAndTest 0x100000u 0x100000UL Blocksize.BS_512 0x100000u 0x100000UL Blocksize.BS_512 testcase

    static member m_CompareVHDX_VHDX_007_data : obj[][] = [|
        [| BatEntryStatePB.PayloadNotPresent;       false; 0; |]
        [| BatEntryStatePB.PayloadUndefined;        false; 2; |]
        [| BatEntryStatePB.PayloadZero;             false; 2; |]
        [| BatEntryStatePB.PayloadUnapped;          false; 2; |]
        [| BatEntryStatePB.PayloadFullyPresent;     false; 1; |]
        [| BatEntryStatePB.PayloadPartiallyPresent; false; 0; |]
        [| BatEntryStatePB.PayloadPartiallyPresent; true;  1; |]
    |]

    [<Theory>]
    [<MemberData( "m_CompareVHDX_VHDX_007_data" )>]
    member _.CompareVHDX_VHDX_007 ( payloadState : BatEntryStatePB ) ( bitmapUsed : bool ) ( expectedSource : int ) =
        task {
            let parentVhdxfname = Path.GetTempFileName()
            let childVhdxfname = Path.GetTempFileName()
            let dynamicVhdxfname = Path.GetTempFileName()
            let parentRawfname = Path.GetTempFileName()
            let childRawfname = Path.GetTempFileName()
            let dynamicRawfname = Path.GetTempFileName()
            let pfa = FileAccessor( parentVhdxfname, 1u, false )
            let cfa = FileAccessor( childVhdxfname, 1u, false )
            let dfa = FileAccessor( dynamicVhdxfname, 1u, false )
            try
                // Create the parent VHDX file.
                do! VhdxCreator.Create None pfa 0x100000u 0x100000u false 0x100000UL Blocksize.BS_512
                let parentData = Array.init 0x100000 ( fun i -> if i % 2 = 0 then 0x33uy else 0x34uy )
                File.WriteAllBytes( parentRawfname, parentData )
                do! VhdxWriter.Write pfa parentRawfname blkcnt_me.zero64

                // Create the child VHDX file.
                do! VhdxCreator.Create ( Some pfa ) cfa 0x100000u 0x100000u false 0x100000UL Blocksize.BS_512
                let childData = Array.init 0x100000 ( fun i -> if i % 2 = 0 then 0xC3uy else 0xC4uy )
                File.WriteAllBytes( childRawfname, childData )
                do! VhdxWriter.Write cfa childRawfname blkcnt_me.zero64

                // Update payload block status of the child VHDX file.
                let! cstr = VhdxReader.ReadVhdx cfa
                cstr.BAT.Payloads.[0] <- { cstr.BAT.Payloads.[0] with State = payloadState }
                let! cVerHd1 = VhdxWriter.WriteUpdatedBAT cfa cstr cstr.LoadedVarHeader [| sec4k_me.ofUInt64( cstr.BAT.BATRegionOffset / 4096UL ) |] cfa.FileSize

                // Update sector bitmap of the child VHDX file.
                if payloadState = BatEntryStatePB.PayloadPartiallyPresent then
                    let sbv = if bitmapUsed then 0xFFuy else 0x00uy
                    Array.fill cstr.BAT.SectorBitmap.[0].Bitmap 0 cstr.BAT.SectorBitmap.[0].Bitmap.Length sbv
                    let bmp4ksec = cstr.BAT.SectorBitmap.[0].FileOffset / 4096UL |> sec4k_me.ofUInt64
                    let! _ = VhdxWriter.WriteUpdatedSB cfa cstr cVerHd1 [| struct( bmp4ksec, ArraySegment( cstr.BAT.SectorBitmap.[0].Bitmap, 0, 4096 ) ) |]
                    ()

                // Create the dynamic VHDX file.
                do! VhdxCreator.Create None dfa 0x100000u 0x100000u false 0x100000UL Blocksize.BS_512
                let dynamicData =
                    match expectedSource with
                    | 0 -> parentData
                    | 1 -> childData
                    | _ -> Array.zeroCreate<byte> 0x100000
                File.WriteAllBytes( dynamicRawfname, dynamicData )
                do! VhdxWriter.Write dfa dynamicRawfname blkcnt_me.zero64

                pfa.Close()
                let! result = VhdxToRaw.CompareVHDX_VHDX cfa dfa

                Assert.True result
            finally
                pfa.Close()
                cfa.Close()
                dfa.Close()
                GlbFunc.DeleteFile parentVhdxfname
                GlbFunc.DeleteFile childVhdxfname
                GlbFunc.DeleteFile dynamicVhdxfname
                GlbFunc.DeleteFile parentRawfname
                GlbFunc.DeleteFile childRawfname
                GlbFunc.DeleteFile dynamicRawfname
        }
