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
    member _.Convert_FullyPresent_Binary_001 () =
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
