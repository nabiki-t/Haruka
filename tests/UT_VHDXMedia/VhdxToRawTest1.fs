//=============================================================================
// Haruka Software Storage.
// VhdxToRawTest1.fs : Test cases for VhdxMerge class.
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

type VhdxToRaw_Test1 () =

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
                fa.Close()
                GlbFunc.DeleteFile fname
                GlbFunc.DeleteFile rawfname
                GlbFunc.DeleteFile outputfname
        }

    static member m_Convert_003_data : obj[][] = [|
        [| BatEntryStatePB.PayloadNotPresent;       false; BatEntryStatePB.PayloadNotPresent;       false; 2; |];
        [| BatEntryStatePB.PayloadNotPresent;       false; BatEntryStatePB.PayloadUndefined;        false; 2; |];
        [| BatEntryStatePB.PayloadNotPresent;       false; BatEntryStatePB.PayloadUnapped;          false; 2; |];
        [| BatEntryStatePB.PayloadNotPresent;       false; BatEntryStatePB.PayloadZero;             false; 2; |];
        [| BatEntryStatePB.PayloadNotPresent;       false; BatEntryStatePB.PayloadPartiallyPresent; false; 2; |];
        [| BatEntryStatePB.PayloadNotPresent;       false; BatEntryStatePB.PayloadPartiallyPresent; true;  1; |];
        [| BatEntryStatePB.PayloadNotPresent;       false; BatEntryStatePB.PayloadFullyPresent;     false; 1; |];
        [| BatEntryStatePB.PayloadUndefined;        false; BatEntryStatePB.PayloadNotPresent;       false; 2; |];
        [| BatEntryStatePB.PayloadUndefined;        false; BatEntryStatePB.PayloadUndefined;        false; 2; |];
        [| BatEntryStatePB.PayloadUndefined;        false; BatEntryStatePB.PayloadUnapped;          false; 2; |];
        [| BatEntryStatePB.PayloadUndefined;        false; BatEntryStatePB.PayloadZero;             false; 2; |];
        [| BatEntryStatePB.PayloadUndefined;        false; BatEntryStatePB.PayloadPartiallyPresent; false; 2; |];
        [| BatEntryStatePB.PayloadUndefined;        false; BatEntryStatePB.PayloadPartiallyPresent; true;  1; |];
        [| BatEntryStatePB.PayloadUndefined;        false; BatEntryStatePB.PayloadFullyPresent;     false; 1; |];
        [| BatEntryStatePB.PayloadUnapped;          false; BatEntryStatePB.PayloadNotPresent;       false; 2; |];
        [| BatEntryStatePB.PayloadUnapped;          false; BatEntryStatePB.PayloadUndefined;        false; 2; |];
        [| BatEntryStatePB.PayloadUnapped;          false; BatEntryStatePB.PayloadUnapped;          false; 2; |];
        [| BatEntryStatePB.PayloadUnapped;          false; BatEntryStatePB.PayloadZero;             false; 2; |];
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
            let rfa = FileAccessor( rVhdxFileName, 1u, false )
            let pfa = FileAccessor( pVhdxFileName, 1u, false )
            let cfa = FileAccessor( cVhdxFileName, 1u, false )
            try
                // Create the root VHDX file.
                do! VhdxCreator.Create None rfa 0x100000u 0x100000u false 0x100000UL Blocksize.BS_512

                // Create the parent VHDX file and write random  data.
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
            finally
                rfa.Close()
                pfa.Close()
                cfa.Close()
                GlbFunc.DeleteFile rVhdxFileName
                GlbFunc.DeleteFile pVhdxFileName
                GlbFunc.DeleteFile pRndFileName
                GlbFunc.DeleteFile cVhdxFileName
                GlbFunc.DeleteFile cRndFileName
                GlbFunc.DeleteFile outputfname
        }

    [<Fact>]
    member _.Convert_004 () =
        task {
            let pVhdxFileName = Path.GetTempFileName()
            let pRndFileName = Path.GetTempFileName()
            let cVhdxFileName = Path.GetTempFileName()
            let cRndFileName = Path.GetTempFileName()
            let outputfname = Path.GetTempFileName()
            let pfa = FileAccessor( pVhdxFileName, 1u, false )
            let cfa = FileAccessor( cVhdxFileName, 1u, false )
            try

                // Create the parent VHDX file and write random  data.
                do! VhdxCreator.Create None pfa 0x100000u 0x100000u false 0x100000UL Blocksize.BS_512
                GlbFunc.CreateRandomFile pRndFileName 0x100000L
                do! VhdxWriter.Write pfa pRndFileName blkcnt_me.zero64

                // Create the child VHDX file and write random data.
                do! VhdxCreator.Create ( Some pfa ) cfa 0x100000u 0x100000u false 0x100000UL Blocksize.BS_512
                GlbFunc.CreateRandomFile cRndFileName 0x100000L
                do! VhdxWriter.Write cfa cRndFileName blkcnt_me.zero64

                // Update the payload status of the child VHDX file.
                let! cstr = VhdxReader.ReadVhdx cfa
                cstr.BAT.Payloads.[0] <- { cstr.BAT.Payloads.[0] with State = PayloadPartiallyPresent }
                let! cVerHd1 = VhdxWriter.WriteUpdatedBAT cfa cstr cstr.LoadedVarHeader [| sec4k_me.ofUInt64( cstr.BAT.BATRegionOffset / 4096UL ) |] cfa.FileSize

                // Update the sector bitmap value of the child VHDX file.
                Array.fill cstr.BAT.SectorBitmap.[0].Bitmap 0 256 0xAAuy
                let bmp4ksec = cstr.BAT.SectorBitmap.[0].FileOffset / 4096UL |> sec4k_me.ofUInt64
                let! _ = VhdxWriter.WriteUpdatedSB cfa cstr cVerHd1 [| struct( bmp4ksec, ArraySegment( cstr.BAT.SectorBitmap.[0].Bitmap, 0, 4096 ) ) |]

                pfa.Close()
                do! VhdxToRaw.Convert cfa outputfname None

                Assert.True ( File.Exists outputfname )
                let resultData = File.ReadAllBytes outputfname
                let pRndData = File.ReadAllBytes pRndFileName
                let cRndData = File.ReadAllBytes cRndFileName
                Assert.StrictEqual( outputfname.Length, pRndFileName.Length )
                Assert.StrictEqual( outputfname.Length, cRndFileName.Length )

                for i = 0 to outputfname.Length - 1 do
                    let expv =
                        if ( i / 512 ) % 2 = 0 then
                            pRndData.[i]
                        else
                            cRndData.[i]
                    Assert.StrictEqual( expv, resultData.[i] )
            finally
                pfa.Close()
                cfa.Close()
                GlbFunc.DeleteFile pVhdxFileName
                GlbFunc.DeleteFile pRndFileName
                GlbFunc.DeleteFile cVhdxFileName
                GlbFunc.DeleteFile cRndFileName
                GlbFunc.DeleteFile outputfname
        }

    [<Fact>]
    member _.Convert_005 () =
        task {
            let fname = Path.GetTempFileName()
            let rawfname = Path.GetTempFileName()
            let outputfname = Path.GetTempFileName()
            let expfname = Path.GetTempFileName()
            let fa = FileAccessor( fname, 1u, false )
            try
                // Create dynamic VHDX file.
                do! VhdxCreator.Create None fa 0x100000u 0x100000u false 0x100000UL Blocksize.BS_512
                GlbFunc.CreateRandomFile rawfname 0x100000L
                do! VhdxWriter.Write fa rawfname blkcnt_me.zero64

                do! VhdxToRaw.Convert fa outputfname ( Some 4UL )

                // compare result
                let rawData = File.ReadAllBytes rawfname
                let fs = File.Open( expfname, FileMode.OpenOrCreate, FileAccess.Write, FileShare.None )
                VhdxToRaw.OutputByHexdump fs rawData 4UL 0UL
                fs.Close()
                fs.Dispose()
                let expStr = File.ReadAllText expfname 
                let actual = File.ReadAllText outputfname
                Assert.StrictEqual( expStr, actual )

            finally
                fa.Close()
                GlbFunc.DeleteFile fname
                GlbFunc.DeleteFile rawfname
                GlbFunc.DeleteFile outputfname
                GlbFunc.DeleteFile expfname
        }

    [<Fact>]
    member _.Convert_006 () =
        task {
            let pVhdxFileName = Path.GetTempFileName()
            let pRndFileName = Path.GetTempFileName()
            let cVhdxFileName = Path.GetTempFileName()
            let cRndFileName = Path.GetTempFileName()
            let outputfname = Path.GetTempFileName()
            let expfname = Path.GetTempFileName()
            let cfa = FileAccessor( cVhdxFileName, 1u, false )
            let pfa = FileAccessor( pVhdxFileName, 1u, false )
            try

                // Create the parent VHDX file and write random data to the parent file.
                do! VhdxCreator.Create None pfa 0x100000u 0x100000u false 0x100000UL Blocksize.BS_512
                GlbFunc.CreateRandomFile pRndFileName 0x100000L
                do! VhdxWriter.Write pfa pRndFileName blkcnt_me.zero64

                // Create the child VHDX file and write random data to the child file.
                do! VhdxCreator.Create ( Some pfa ) cfa 0x100000u 0x100000u false 0x100000UL Blocksize.BS_512
                GlbFunc.CreateRandomFile cRndFileName 0x100000L
                do! VhdxWriter.Write cfa cRndFileName blkcnt_me.zero64

                // Update the child payload status and sector bitmap.
                let! cstr = VhdxReader.ReadVhdx cfa
                cstr.BAT.Payloads.[0] <- { cstr.BAT.Payloads.[0] with State = BatEntryStatePB.PayloadPartiallyPresent }
                let! cVerHd1 = VhdxWriter.WriteUpdatedBAT cfa cstr cstr.LoadedVarHeader [| sec4k_me.ofUInt64( cstr.BAT.BATRegionOffset / 4096UL ) |] cfa.FileSize
                Array.fill cstr.BAT.SectorBitmap.[0].Bitmap 0 256 0xAAuy
                let bmp4ksec = cstr.BAT.SectorBitmap.[0].FileOffset / 4096UL |> sec4k_me.ofUInt64
                let! _ = VhdxWriter.WriteUpdatedSB cfa cstr cVerHd1 [| struct( bmp4ksec, ArraySegment( cstr.BAT.SectorBitmap.[0].Bitmap, 0, 4096 ) ) |]

                pfa.Close()
                do! VhdxToRaw.Convert cfa outputfname ( Some 4UL )

                let pRndData = File.ReadAllBytes pRndFileName
                let cRndData = File.ReadAllBytes cRndFileName
                let expectedRaw = Array.zeroCreate<byte> 0x100000
                for secIdx = 0 to 0x100000 / 512 - 1 do
                    let src = if secIdx % 2 = 1 then cRndData else pRndData
                    Array.blit src ( secIdx * 512 ) expectedRaw ( secIdx * 512 ) 512

                // compare result
                let fs = File.Open( expfname, FileMode.OpenOrCreate, FileAccess.Write, FileShare.None )
                VhdxToRaw.OutputByHexdump fs expectedRaw 4UL 0UL
                fs.Close()
                fs.Dispose()
                let expStr = File.ReadAllText expfname 
                let actual = File.ReadAllText outputfname
                Assert.StrictEqual( expStr, actual )

            finally
                cfa.Close()
                pfa.Close()
                GlbFunc.DeleteFile pVhdxFileName
                GlbFunc.DeleteFile pRndFileName
                GlbFunc.DeleteFile cVhdxFileName
                GlbFunc.DeleteFile cRndFileName
                GlbFunc.DeleteFile outputfname
                GlbFunc.DeleteFile expfname
        }

    [<Fact>]
    member _.Convert_007 () =
        task {
            let pVhdxFileName = Path.GetTempFileName()
            let cVhdxFileName = Path.GetTempFileName()
            let cRndFileName = Path.GetTempFileName()
            let outputfname = Path.GetTempFileName()
            let expfname = Path.GetTempFileName()
            let cfa = FileAccessor( cVhdxFileName, 1u, false )
            let pfa = FileAccessor( pVhdxFileName, 1u, false )
            try

                // Create the parent VHDX file and write random data to the parent file.
                do! VhdxCreator.Create None pfa 0x100000u 0x100000u false 0x100000UL Blocksize.BS_512

                // Create the child VHDX file and write random data to the child file.
                do! VhdxCreator.Create ( Some pfa ) cfa 0x100000u 0x100000u false 0x100000UL Blocksize.BS_512
                GlbFunc.CreateRandomFile cRndFileName 0x100000L
                do! VhdxWriter.Write cfa cRndFileName blkcnt_me.zero64

                // Update the child payload status and sector bitmap.
                let! cstr = VhdxReader.ReadVhdx cfa
                cstr.BAT.Payloads.[0] <- { cstr.BAT.Payloads.[0] with State = BatEntryStatePB.PayloadPartiallyPresent }
                let! cVerHd1 = VhdxWriter.WriteUpdatedBAT cfa cstr cstr.LoadedVarHeader [| sec4k_me.ofUInt64( cstr.BAT.BATRegionOffset / 4096UL ) |] cfa.FileSize
                Array.fill cstr.BAT.SectorBitmap.[0].Bitmap 0 cstr.BAT.SectorBitmap.[0].Bitmap.Length 0x00uy
                let bmp4ksec = cstr.BAT.SectorBitmap.[0].FileOffset / 4096UL |> sec4k_me.ofUInt64
                let! _ = VhdxWriter.WriteUpdatedSB cfa cstr cVerHd1 [| struct( bmp4ksec, ArraySegment( cstr.BAT.SectorBitmap.[0].Bitmap, 0, 4096 ) ) |]

                pfa.Close()
                do! VhdxToRaw.Convert cfa outputfname ( Some 4UL )

                // compare result
                let expectedRaw = Array.zeroCreate<byte> 0x100000
                let fs = File.Open( expfname, FileMode.OpenOrCreate, FileAccess.Write, FileShare.None )
                VhdxToRaw.OutputByHexdump fs expectedRaw 4UL 0UL
                fs.Close()
                fs.Dispose()
                let expStr = File.ReadAllText expfname 
                let actual = File.ReadAllText outputfname
                Assert.StrictEqual( expStr, actual )

            finally
                pfa.Close()
                cfa.Close()
                GlbFunc.DeleteFile pVhdxFileName
                GlbFunc.DeleteFile cVhdxFileName
                GlbFunc.DeleteFile cRndFileName
                GlbFunc.DeleteFile outputfname
                GlbFunc.DeleteFile expfname
        }

    [<Fact>]
    member _.Convert_008 () =
        task {
            let fname = Path.GetTempFileName()
            let rawfname = Path.GetTempFileName()
            let outputfname = Path.GetTempFileName()
            let expfname = Path.GetTempFileName()
            let fa = FileAccessor( fname, 1u, false )
            try
                // Create a dynamic VHDX file.
                do! VhdxCreator.Create None fa 0x100000u 0x100000u false 0x100000UL Blocksize.BS_512
                GlbFunc.CreateRandomFile rawfname 0x100000L
                do! VhdxWriter.Write fa rawfname blkcnt_me.zero64

                // Update the payload status
                let! str = VhdxReader.ReadVhdx fa
                str.BAT.Payloads.[0] <- { str.BAT.Payloads.[0] with State = BatEntryStatePB.PayloadZero }
                let! _ = VhdxWriter.WriteUpdatedBAT fa str str.LoadedVarHeader [| sec4k_me.ofUInt64( str.BAT.BATRegionOffset / 4096UL ) |] fa.FileSize

                do! VhdxToRaw.Convert fa outputfname ( Some 4UL )

                // compare result
                let expectedRaw = Array.zeroCreate<byte> 0x100000
                let fs = File.Open( expfname, FileMode.OpenOrCreate, FileAccess.Write, FileShare.None )
                VhdxToRaw.OutputByHexdump fs expectedRaw 4UL 0UL
                fs.Close()
                fs.Dispose()
                let expStr = File.ReadAllText expfname 
                let actual = File.ReadAllText outputfname
                Assert.StrictEqual( expStr, actual )

            finally
                fa.Close()
                GlbFunc.DeleteFile fname
                GlbFunc.DeleteFile rawfname
                GlbFunc.DeleteFile outputfname
                GlbFunc.DeleteFile expfname
        }

    [<Fact>]
    member _.Convert_009 () =
        task {
            let pVhdxFileName = Path.GetTempFileName()
            let pRndFileName = Path.GetTempFileName()
            let cVhdxFileName = Path.GetTempFileName()
            let cRndFileName = Path.GetTempFileName()
            let outputfname = Path.GetTempFileName()
            let cfa = FileAccessor( cVhdxFileName, 1u, false )
            let pfa = FileAccessor( pVhdxFileName, 1u, false )
            try
                // Create the parent VHDX file and write random  data.
                do! VhdxCreator.Create None pfa 0x100000u 0x200000u false 0x400000UL Blocksize.BS_4096
                GlbFunc.CreateRandomFile pRndFileName 0x400000L
                do! VhdxWriter.Write pfa pRndFileName blkcnt_me.zero64

                // Create the child VHDX file and write random data.
                do! VhdxCreator.Create ( Some pfa ) cfa 0x200000u 0x100000u false 0x400000UL Blocksize.BS_4096
                GlbFunc.CreateRandomFile cRndFileName 0x400000L
                do! VhdxWriter.Write cfa cRndFileName blkcnt_me.zero64

                // Update the payload status of the child VHDX file.
                let! cstr = VhdxReader.ReadVhdx cfa
                cstr.BAT.Payloads.[0] <- { cstr.BAT.Payloads.[0] with State = BatEntryStatePB.PayloadFullyPresent }
                cstr.BAT.Payloads.[1] <- { cstr.BAT.Payloads.[1] with State = BatEntryStatePB.PayloadPartiallyPresent }
                cstr.BAT.Payloads.[2] <- { cstr.BAT.Payloads.[2] with State = BatEntryStatePB.PayloadUndefined }
                cstr.BAT.Payloads.[3] <- { cstr.BAT.Payloads.[3] with State = BatEntryStatePB.PayloadNotPresent }
                let! cVerHd1 = VhdxWriter.WriteUpdatedBAT cfa cstr cstr.LoadedVarHeader [| sec4k_me.ofUInt64( cstr.BAT.BATRegionOffset / 4096UL ) |] cfa.FileSize

                // Update the sector bitmap value of the child VHDX file.
                Array.fill cstr.BAT.SectorBitmap.[0].Bitmap 0 128 0x55uy
                let bmp4ksec = cstr.BAT.SectorBitmap.[0].FileOffset / 4096UL |> sec4k_me.ofUInt64
                let! _ = VhdxWriter.WriteUpdatedSB cfa cstr cVerHd1 [| struct( bmp4ksec, ArraySegment( cstr.BAT.SectorBitmap.[0].Bitmap, 0, 4096 ) ) |]

                pfa.Close()
                do! VhdxToRaw.Convert cfa outputfname None

                Assert.True ( File.Exists outputfname )
                let resultData = File.ReadAllBytes outputfname

                let pRndData = File.ReadAllBytes pRndFileName
                let cRndData = File.ReadAllBytes cRndFileName

                for i = 0 to 0xFFFFF do
                    // 0 .. 0xFFFFF
                    Assert.StrictEqual( cRndData.[i], resultData.[i] )
                    // 0x100000 .. 0x1FFFFF
                    if ( i / 4096 ) % 2 = 0 then
                        Assert.StrictEqual( cRndData.[i+0x100000], resultData.[i+0x100000] )
                    else
                        Assert.StrictEqual( pRndData.[i+0x100000], resultData.[i+0x100000] )
                    // 0x200000 .. 0x2FFFFF
                    Assert.StrictEqual( 0uy, resultData.[i+0x200000] )
                    // 0x300000 .. 0x3FFFFF
                    Assert.StrictEqual( pRndData.[i+0x300000], resultData.[i+0x300000] )

            finally
                cfa.Close()
                pfa.Close()
                GlbFunc.DeleteFile pVhdxFileName
                GlbFunc.DeleteFile pRndFileName
                GlbFunc.DeleteFile cVhdxFileName
                GlbFunc.DeleteFile cRndFileName
                GlbFunc.DeleteFile outputfname
        }

    [<Theory>]
    [<InlineData( 0L )>]
    [<InlineData( 1L )>]
    [<InlineData( 1024L )>]
    [<InlineData( 1048576L )>]
    [<InlineData( 1048577L )>]
    [<InlineData( 2097152L )>]
    member _.CompareRAW_RAW_001 ( size : int64 ) =
        let fname1 = Path.GetTempFileName()
        let fname2 = Path.GetTempFileName()
        try
            GlbFunc.CreateRandomFile fname1 size
            File.Copy( fname1, fname2, true )
            let actual = VhdxToRaw.CompareRAW_RAW fname1 fname2
            Assert.True actual
        finally
            GlbFunc.DeleteFile fname1
            GlbFunc.DeleteFile fname2

    [<Fact>]
    member _.CompareRAW_RAW_002() =
        let fname1 = Path.GetTempFileName()
        let fname2 = Path.GetTempFileName()
        try
            GlbFunc.CreateRandomFile fname1 1024L
            GlbFunc.CreateRandomFile fname2 1023L
            let actual = VhdxToRaw.CompareRAW_RAW fname1 fname2
            Assert.False actual
        finally
            GlbFunc.DeleteFile fname1
            GlbFunc.DeleteFile fname2

    [<Theory>]
    [<InlineData( 100L, 0L )>]
    [<InlineData( 100L, 99L )>]
    [<InlineData( 2097152L, 1048576L )>]
    [<InlineData( 2097152L, 2097151L )>]
    member _.CompareRAW_RAW_003 ( size : int64 ) ( diffPos : int64 ) =
        let fname1 = Path.GetTempFileName()
        let fname2 = Path.GetTempFileName()
        try
            GlbFunc.CreateRandomFile fname1 size
            File.Copy( fname1, fname2, true )

            let buf = File.ReadAllBytes fname2
            buf.[int diffPos] <- buf.[int diffPos] ^^^ 0xFFuy
            File.WriteAllBytes( fname2, buf )

            let actual = VhdxToRaw.CompareRAW_RAW fname1 fname2
            Assert.False actual
        finally
            GlbFunc.DeleteFile fname1
            GlbFunc.DeleteFile fname2

    [<Fact>]
    member _.CompareRAW_RAW_Fail_001() =
        let fname1 = Path.GetTempFileName()
        let fname2 = Path.GetTempFileName()
        try
            File.Delete fname1
            let r = Assert.Throws<FileNotFoundException>( fun () ->
                VhdxToRaw.CompareRAW_RAW fname1 fname2 |> ignore
            )
            Assert.StrictEqual( fname1, r.FileName )
        finally
            GlbFunc.DeleteFile fname2

    [<Fact>]
    member _.CompareRAW_RAW_Fail_002() =
        let fname1 = Path.GetTempFileName()
        let fname2 = Path.GetTempFileName()
        try
            GlbFunc.CreateRandomFile fname1 1024L
            File.Delete fname2
            let r = Assert.Throws<FileNotFoundException>( fun () ->
                VhdxToRaw.CompareRAW_RAW fname1 fname2 |> ignore
            )
            Assert.StrictEqual( fname2, r.FileName )
        finally
            GlbFunc.DeleteFile fname1
