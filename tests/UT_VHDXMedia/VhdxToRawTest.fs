//=============================================================================
// Haruka Software Storage.
// VhdxToRawTest.fs : Test cases for VhdxMerge class.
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

type VhdxToRaw_Test () =

    [<Fact>]
    member _.OutputByHexdump_EmptyArray_001() =
        let fname = Path.GetTempFileName()
        try
            use fs = new FileStream( fname, FileMode.Open, FileAccess.Write, FileShare.None )
            VhdxToRaw.OutputByHexdump fs Array.empty<byte> 4UL 0UL
            Assert.StrictEqual( 0L, fs.Length )
        finally
            File.Delete fname

    [<Fact>]
    member _.OutputByHexdump_DigitsOne_002() =
        let fname = Path.GetTempFileName()
        try
            use fs = new FileStream( fname, FileMode.Open, FileAccess.Write, FileShare.None )
            VhdxToRaw.OutputByHexdump fs [| 0x00uy; 0xFFuy; 0x10uy |] 1UL 0UL
            fs.Flush()
            fs.Close()
            let actual = File.ReadAllText( fname, Encoding.UTF8 )
            Assert.StrictEqual( "0000000000000000  00 " + Environment.NewLine +
                                "0000000000000001  FF " + Environment.NewLine +
                                "0000000000000002  10 " + Environment.NewLine, actual )
        finally
            File.Delete fname

    [<Fact>]
    member _.OutputByHexdump_DigitsAndLineBranches_003() =
        let fname = Path.GetTempFileName()
        try
            use fs = new FileStream( fname, FileMode.Open, FileAccess.Write, FileShare.None )
            VhdxToRaw.OutputByHexdump fs [| 0x00uy; 0x11uy; 0xFFuy; 0xABuy; 0x12uy |] 4UL 0UL
            fs.Flush()
            fs.Close()
            let actual = File.ReadAllText( fname, Encoding.UTF8 )
            Assert.StrictEqual( "0000000000000000  00 11 FF AB" + Environment.NewLine +
                                "0000000000000004  12 ", actual )
        finally
            File.Delete fname

    [<Theory>]
    [<InlineData( 0x10UL )>]
    [<InlineData( 1UL )>]
    member _.OutputByHexdump_StartPosition_004 ( n : uint64 ) =
        let fname = Path.GetTempFileName()
        try
            use fs = new FileStream( fname, FileMode.Open, FileAccess.Write, FileShare.None )
            VhdxToRaw.OutputByHexdump fs [| 0xAAuy; 0xBBuy; 0xCCuy; 0xDDuy |] 4UL n
            fs.Flush()
            fs.Close()
            let actual = File.ReadAllText( fname, Encoding.UTF8 )

            let expected =
                if n = 0x10UL then
                    "0000000000000010  AA BB CC DD" + Environment.NewLine
                elif n = 1UL then
                    "AA BB CC" + Environment.NewLine + "0000000000000004  DD "
                else
                    ""
            Assert.StrictEqual( expected, actual )
        finally
            File.Delete fname

    [<Fact>]
    member _.OutputByHexdump_DigitsZero_005() =
        let fname = Path.GetTempFileName()
        try
            use fs = new FileStream( fname, FileMode.Open, FileAccess.Write, FileShare.None )
            let r = Assert.Throws<ArgumentOutOfRangeException>( fun () ->
                VhdxToRaw.OutputByHexdump fs [| 0x01uy |] 0UL 0UL
            )
            Assert.StrictEqual( "digits", r.ParamName )
            Assert.StrictEqual( 0L, fs.Length )
        finally
            File.Delete fname

    [<Fact>]
    member _.OutputByHexdump_ClosedStream_007() =
        let fname = Path.GetTempFileName()
        try
            let fs = new FileStream( fname, FileMode.Open, FileAccess.Write, FileShare.None )
            fs.Close()
            Assert.Throws<ObjectDisposedException>( fun () ->
                VhdxToRaw.OutputByHexdump fs [| 0x01uy |] 4UL 0UL
            ) |> ignore
        finally
            File.Delete fname

    [<Fact>]
    member _.Convert_Fail_001 () =
        task {
            let fname = Path.GetTempFileName()
            let outputPath = Path.GetTempFileName()
            let fa = FileAccessor( fname, 1u, false )
            try
                let! r =
                    Assert.ThrowsAsync<VhdxMediaException>( fun () -> task {
                        do! VhdxToRaw.Convert fa outputPath None
                    } )
                Assert.StartsWith( "The VHDX file is too small", r.Message )
                Assert.True( File.Exists outputPath )
            finally
                fa.Close()
                GlbFunc.DeleteFile fname
                GlbFunc.DeleteFile outputPath
        }

    [<Fact>]
    member _.Convert_001 () =
        VhdxTestFunc.CreateDynamicVHDXFileAndTest( fun fa -> task {
            let rawfname = Path.GetTempFileName()
            let outputPath = Path.GetTempFileName()
            try
                let rawData = Array.init 0x100000 ( fun i -> byte ( i % 251 ) )
                File.WriteAllBytes( rawfname, rawData )
                File.WriteAllBytes( outputPath, Array.init 4096 ( fun _ -> 0xEEuy ) )

                do! VhdxWriter.Write fa rawfname blkcnt_me.zero64
                do! VhdxToRaw.Convert fa outputPath None

                let output = File.ReadAllBytes outputPath
                Assert.StrictEqual( 0x4000000, output.Length )
                Assert.True( output.[ 0 .. 0xFFFFF ] = rawData )
                Assert.All( output.[ 0x100000 .. ], fun b -> Assert.StrictEqual( 0uy, b ) )
            finally
                GlbFunc.DeleteFile rawfname
                GlbFunc.DeleteFile outputPath
        } )

    static member m_Convert_002_data : obj[][] = [|
        [| BatEntryStatePB.PayloadNotPresent; false |];
        [| BatEntryStatePB.PayloadUndefined; false |];
        [| BatEntryStatePB.PayloadZero; false |];
        [| BatEntryStatePB.PayloadUnapped; false |];
        [| BatEntryStatePB.PayloadFullyPresent; true |];
    |]

    [<Theory>]
    [<MemberData( "m_Convert_002_data" )>]
    member _.Convert_002 ( state : BatEntryStatePB ) ( writeData : bool ) =
        task {
            let fname = Path.GetTempFileName()
            let rawfname = Path.GetTempFileName()
            let outputfname = Path.GetTempFileName()
            let fa = FileAccessor( fname, 1u, false )
            try
                do! VhdxCreator.Create None fa 0x100000u 0x100000u false 0x100000UL Blocksize.BS_512

                if writeData then
                    GlbFunc.CreateRandomFile rawfname 0x100000L
                    do! VhdxWriter.Write fa rawfname blkcnt_me.zero64


                let! str = VhdxReader.ReadVhdx fa
                str.BAT.Payloads.[0] <- { str.BAT.Payloads.[0] with State = state }
                let! _ = VhdxWriter.WriteUpdatedBAT fa str str.LoadedVarHeader [| sec4k_me.ofUInt64( str.BAT.BATRegionOffset / 4096UL ) |] fa.FileSize
                do! VhdxToRaw.Convert fa outputfname None

                let resultData = File.ReadAllBytes outputfname
                if writeData then
                    let rawData = File.ReadAllBytes rawfname
                    Assert.True(( rawData = resultData ))
                else
                    Assert.All( resultData, fun b -> Assert.StrictEqual( 0uy, b ) )
            finally
                GlbFunc.DeleteFile fname
                GlbFunc.DeleteFile rawfname
                GlbFunc.DeleteFile outputfname
        }

    static member m_Convert_003_data : obj[][] = [|
        [| BatEntryStatePB.PayloadNotPresent;       false; BatEntryStatePB.PayloadNotPresent;       false; 2; |];
        [| BatEntryStatePB.PayloadNotPresent;       false; BatEntryStatePB.PayloadPartiallyPresent; false; 2; |];
        [| BatEntryStatePB.PayloadNotPresent;       false; BatEntryStatePB.PayloadPartiallyPresent; true;  1; |];
        [| BatEntryStatePB.PayloadNotPresent;       false; BatEntryStatePB.PayloadFullyPresent;     false; 1; |];
        [| BatEntryStatePB.PayloadUndefined;        false; BatEntryStatePB.PayloadNotPresent;       false; 2; |];
        [| BatEntryStatePB.PayloadUndefined;        false; BatEntryStatePB.PayloadPartiallyPresent; false; 2; |];
        [| BatEntryStatePB.PayloadUndefined;        false; BatEntryStatePB.PayloadPartiallyPresent; true;  1; |];
        [| BatEntryStatePB.PayloadUndefined;        false; BatEntryStatePB.PayloadFullyPresent;     false; 1; |];
        [| BatEntryStatePB.PayloadUnapped;          false; BatEntryStatePB.PayloadNotPresent;       false; 2; |];
        [| BatEntryStatePB.PayloadUnapped;          false; BatEntryStatePB.PayloadPartiallyPresent; false; 2; |];
        [| BatEntryStatePB.PayloadUnapped;          false; BatEntryStatePB.PayloadPartiallyPresent; true;  1; |];
        [| BatEntryStatePB.PayloadUnapped;          false; BatEntryStatePB.PayloadFullyPresent;     false; 1; |];
        [| BatEntryStatePB.PayloadZero;             false; BatEntryStatePB.PayloadNotPresent;       false; 2; |];
        [| BatEntryStatePB.PayloadZero;             false; BatEntryStatePB.PayloadUndefined;        false; 2; |];
        [| BatEntryStatePB.PayloadZero;             false; BatEntryStatePB.PayloadUnapped;          false; 2; |];
        [| BatEntryStatePB.PayloadZero;             false; BatEntryStatePB.PayloadZero;             false; 2; |];
        [| BatEntryStatePB.PayloadZero;             false; BatEntryStatePB.PayloadPartiallyPresent; false; 2; |];
        [| BatEntryStatePB.PayloadZero;             false; BatEntryStatePB.PayloadPartiallyPresent; true;  1; |];
        [| BatEntryStatePB.PayloadZero;             false; BatEntryStatePB.PayloadFullyPresent;     false; 1; |];
        [| BatEntryStatePB.PayloadFullyPresent;     false; BatEntryStatePB.PayloadNotPresent;       false; 0; |];
        [| BatEntryStatePB.PayloadFullyPresent;     false; BatEntryStatePB.PayloadUndefined;        false; 2; |];
        [| BatEntryStatePB.PayloadFullyPresent;     false; BatEntryStatePB.PayloadUnapped;          false; 2; |];
        [| BatEntryStatePB.PayloadFullyPresent;     false; BatEntryStatePB.PayloadZero;             false; 2; |];
        [| BatEntryStatePB.PayloadFullyPresent;     false; BatEntryStatePB.PayloadPartiallyPresent; false; 0; |];
        [| BatEntryStatePB.PayloadFullyPresent;     false; BatEntryStatePB.PayloadPartiallyPresent; true;  1; |];
        [| BatEntryStatePB.PayloadFullyPresent;     false; BatEntryStatePB.PayloadFullyPresent;     false; 1; |];
        [| BatEntryStatePB.PayloadPartiallyPresent; false; BatEntryStatePB.PayloadNotPresent;       false; 2; |];
        [| BatEntryStatePB.PayloadPartiallyPresent; false; BatEntryStatePB.PayloadUndefined;        false; 2; |];
        [| BatEntryStatePB.PayloadPartiallyPresent; false; BatEntryStatePB.PayloadUnapped;          false; 2; |];
        [| BatEntryStatePB.PayloadPartiallyPresent; false; BatEntryStatePB.PayloadZero;             false; 2; |];
        [| BatEntryStatePB.PayloadPartiallyPresent; false; BatEntryStatePB.PayloadPartiallyPresent; false; 2; |];
        [| BatEntryStatePB.PayloadPartiallyPresent; false; BatEntryStatePB.PayloadPartiallyPresent; true;  1; |];
        [| BatEntryStatePB.PayloadPartiallyPresent; false; BatEntryStatePB.PayloadFullyPresent;     false; 1; |];
        [| BatEntryStatePB.PayloadPartiallyPresent; true;  BatEntryStatePB.PayloadNotPresent;       false; 0; |];
        [| BatEntryStatePB.PayloadPartiallyPresent; true;  BatEntryStatePB.PayloadUndefined;        false; 2; |];
        [| BatEntryStatePB.PayloadPartiallyPresent; true;  BatEntryStatePB.PayloadUnapped;          false; 2; |];
        [| BatEntryStatePB.PayloadPartiallyPresent; true;  BatEntryStatePB.PayloadZero;             false; 2; |];
        [| BatEntryStatePB.PayloadPartiallyPresent; true;  BatEntryStatePB.PayloadPartiallyPresent; false; 0; |];
        [| BatEntryStatePB.PayloadPartiallyPresent; true;  BatEntryStatePB.PayloadPartiallyPresent; true;  1; |];
        [| BatEntryStatePB.PayloadPartiallyPresent; true;  BatEntryStatePB.PayloadFullyPresent;     false; 1; |];
    |]

    [<Theory>]
    [<MemberData( "m_Convert_003_data" )>]
    member _.Convert_003 ( parentState : BatEntryStatePB ) ( pused : bool ) ( childState : BatEntryStatePB ) ( cused : bool ) ( expr : int ) =
        task {
            let rVhdxFileName = Path.GetTempFileName()
            let pVhdxFileName = Path.GetTempFileName()
            let pRndFileName = Path.GetTempFileName()
            let cVhdxFileName = Path.GetTempFileName()
            let cRndFileName = Path.GetTempFileName()
            let outputfname = Path.GetTempFileName()

            let cfa = FileAccessor( cVhdxFileName, 1u, false )

            // Create the root VHDX file.
            let rfa = FileAccessor( rVhdxFileName, 1u, false )
            do! VhdxCreator.Create None rfa 0x100000u 0x100000u false 0x100000UL Blocksize.BS_512

            // Create the parent VHDX file and write random  data.
            let pfa = FileAccessor( pVhdxFileName, 1u, false )
            do! VhdxCreator.Create ( Some rfa ) pfa 0x100000u 0x100000u false 0x100000UL Blocksize.BS_512
            GlbFunc.CreateRandomFile pRndFileName 0x100000L
            do! VhdxWriter.Write pfa pRndFileName blkcnt_me.zero64

            // Update the payload status of the parent VHDX file.
            let! pstr = VhdxReader.ReadVhdx pfa
            pstr.BAT.Payloads.[0] <- { pstr.BAT.Payloads.[0] with State = parentState }
            let! pVerHd1 = VhdxWriter.WriteUpdatedBAT pfa pstr pstr.LoadedVarHeader [| sec4k_me.ofUInt64( pstr.BAT.BATRegionOffset / 4096UL ) |] pfa.FileSize
            if parentState = BatEntryStatePB.PayloadPartiallyPresent then
                let sbv = if pused then 0xFFuy else 0x00uy;
                Array.fill pstr.BAT.SectorBitmap.[0].Bitmap 0 pstr.BAT.SectorBitmap.[0].Bitmap.Length sbv
                let bmp4ksec = pstr.BAT.SectorBitmap.[0].FileOffset / 4096UL |> sec4k_me.ofUInt64
                let! _ = VhdxWriter.WriteUpdatedSB pfa pstr pVerHd1 [| struct( bmp4ksec, ArraySegment( pstr.BAT.SectorBitmap.[0].Bitmap, 0, 4096 ) ) |]
                ()

            // Create the child VHDX file and write random data.
            do! VhdxCreator.Create ( Some pfa ) cfa 0x100000u 0x100000u false 0x100000UL Blocksize.BS_512
            GlbFunc.CreateRandomFile cRndFileName 0x100000L
            do! VhdxWriter.Write cfa cRndFileName blkcnt_me.zero64

            // Update the payload status of the child VHDX file.
            let! cstr = VhdxReader.ReadVhdx cfa
            cstr.BAT.Payloads.[0] <- { cstr.BAT.Payloads.[0] with State = childState }
            let! cVerHd1 = VhdxWriter.WriteUpdatedBAT cfa cstr cstr.LoadedVarHeader [| sec4k_me.ofUInt64( cstr.BAT.BATRegionOffset / 4096UL ) |] cfa.FileSize

            // Update the sector bitmap value of the child VHDX file.
            if childState = BatEntryStatePB.PayloadPartiallyPresent then
                let sbv = if cused then 0xFFuy else 0x00uy;
                Array.fill cstr.BAT.SectorBitmap.[0].Bitmap 0 cstr.BAT.SectorBitmap.[0].Bitmap.Length sbv
                let bmp4ksec = cstr.BAT.SectorBitmap.[0].FileOffset / 4096UL |> sec4k_me.ofUInt64
                let! _ = VhdxWriter.WriteUpdatedSB cfa cstr cVerHd1 [| struct( bmp4ksec, ArraySegment( cstr.BAT.SectorBitmap.[0].Bitmap, 0, 4096 ) ) |]
                ()

            pfa.Close()
            rfa.Close()
            do! VhdxToRaw.Convert cfa outputfname None

            Assert.True ( File.Exists outputfname )
            let resultData = File.ReadAllBytes outputfname

            match expr with
            | 0 ->
                let expData = File.ReadAllBytes pRndFileName
                Assert.True(( expData = resultData ))
            | 1 ->
                let expData = File.ReadAllBytes cRndFileName
                Assert.True(( expData = resultData ))
            | _ ->
                let expData = Array.zeroCreate<byte> 0x100000
                Assert.True(( expData = resultData ))

            GlbFunc.DeleteFile rVhdxFileName
            GlbFunc.DeleteFile pVhdxFileName
            GlbFunc.DeleteFile pRndFileName
            GlbFunc.DeleteFile cVhdxFileName
            GlbFunc.DeleteFile cRndFileName
            GlbFunc.DeleteFile outputfname
        }
