//=============================================================================
// Haruka Software Storage.
// VhdxLogManagerTest.fs : Test cases for VhdxLogManager class.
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
open System.Xml.Linq

open Xunit

open Haruka.Constants
open Haruka.Commons
open Haruka.Media.VhdxUtil
open Haruka.Test

//=============================================================================
// Type definitions

//=============================================================================
// Class implementation

type VhdxLogManager_Test () =

    [<Fact>]
    member _.Constructor_001 () =
        VhdxTestFunc.CreateDynamicVHDXFileAndTest ( fun fa -> task {
            let! str = VhdxReader.ReadVhdx fa
            let logManager = VhdxLogManager( lun_me.zero, fa, str.ImmHeader, str.LoadedVarHeader )
            Assert.StrictEqual( Guid.Empty, logManager.VarHeader.LogGuid )
            Assert.StrictEqual( str.LoadedVarHeader.SequenceNumber + 1UL, logManager.VarHeader.SequenceNumber )
        } )

    [<Fact>]
    member _.Constructor_002 () =
        VhdxTestFunc.CreateDynamicVHDXFileAndTest ( fun fa -> task {
            let! str = VhdxReader.ReadVhdx fa
            let immhd = { str.ImmHeader with LogLength = 0x100000u }
            let _ = VhdxLogManager( lun_me.zero, fa, immhd, str.LoadedVarHeader )
            ()
        } )

    [<Theory>]
    [<InlineData( 0u, "The log area is too small." )>]
    [<InlineData( 0xFFFFFu, "The log area is too small." )>]
    [<InlineData( 0x100001u, "The log area length is not a multiple of 1MB." )>]
    member _.Constructor_Fail_001 ( logsize : uint32 ) ( expmsg : string ) =
        VhdxTestFunc.CreateDynamicVHDXFileAndTest ( fun fa -> task {
            let! str = VhdxReader.ReadVhdx fa
            let ex =
                Assert.Throws< VhdxMediaException > ( fun () ->
                    let immhd = { str.ImmHeader with LogLength = logsize }
                    let _ = VhdxLogManager( lun_me.zero, fa, immhd, str.LoadedVarHeader )
                    ()
                )
            Assert.Equal ( expmsg, ex.Message )
        } )

    [<Fact>]
    member _.UpdateDataWriteGuid_001 () =
        VhdxTestFunc.CreateDynamicVHDXFileAndTest ( fun fa -> task {
            let! str = VhdxReader.ReadVhdx fa
            let oldDataWriteGuid = Guid "11111111-1111-1111-1111-111111111111"
            let loadedHeader = { str.LoadedVarHeader with DataWriteGuid = oldDataWriteGuid }
            let logManager = VhdxLogManager( lun_me.zero, fa, str.ImmHeader, loadedHeader )

            do! logManager.UpdateDataWriteGuid()

            Assert.NotEqual( oldDataWriteGuid, logManager.VarHeader.DataWriteGuid )
            Assert.NotStrictEqual( Guid.Empty, logManager.VarHeader.DataWriteGuid )
            Assert.StrictEqual( loadedHeader.SequenceNumber + 3UL, logManager.VarHeader.SequenceNumber )
        } )

    [<Fact>]
    member _.UpdateDataWriteGuid_002 () =
        VhdxTestFunc.CreateDynamicVHDXFileAndTest ( fun fa -> task {
            let! str = VhdxReader.ReadVhdx fa
            let oldDataWriteGuid = Guid "22222222-2222-2222-2222-222222222222"
            let loadedHeader = { str.LoadedVarHeader with DataWriteGuid = oldDataWriteGuid }
            let logManager = VhdxLogManager( lun_me.zero, fa, str.ImmHeader, loadedHeader )

            do! logManager.UpdateDataWriteGuid()

            let header1 = Array.zeroCreate<byte> 4096
            let header2 = Array.zeroCreate<byte> 4096
            do! fa.ReadArray 65536UL header1
            do! fa.ReadArray 131072UL header2

            let fileDataWriteGuid1 = ByteFunc.ReadGuid header1 32u
            let fileDataWriteGuid2 = ByteFunc.ReadGuid header2 32u
            Assert.StrictEqual( logManager.VarHeader.DataWriteGuid, fileDataWriteGuid1 )
            Assert.StrictEqual( logManager.VarHeader.DataWriteGuid, fileDataWriteGuid2 )
            Assert.NotEqual( oldDataWriteGuid, fileDataWriteGuid1 )
            Assert.NotEqual( oldDataWriteGuid, fileDataWriteGuid2 )

            let! str2 = VhdxReader.ReadVhdx fa
            Assert.True(( fileDataWriteGuid1 = str2.LoadedVarHeader.DataWriteGuid || fileDataWriteGuid2 = str2.LoadedVarHeader.DataWriteGuid ))
            Assert.StrictEqual( loadedHeader.SequenceNumber + 2UL, str2.LoadedVarHeader.SequenceNumber )
        } )

    [<Fact>]
    member _.UpdateBATEntries_Fail_001 () =
        VhdxTestFunc.CreateDynamicVHDXFileAndTest ( fun fa -> task {
            let! str = VhdxReader.ReadVhdx fa
            let logManager = VhdxLogManager( lun_me.zero, fa, str.ImmHeader, str.LoadedVarHeader )
            let originalFileSize = fa.FileSize
            let requiredFileSize = 0x5000000UL
            let outOfRange4K = sec4k_me.ofUInt64 0xFFFFFFFFFFFFFFFEUL

            let! ex =
                Assert.ThrowsAsync<VhdxMediaException>( fun () -> task {
                    do! logManager.UpdateBATEntries str [| outOfRange4K |] requiredFileSize
                })
            Assert.StartsWith( "Out of range 4K sector number", ex.Message )
            Assert.StrictEqual( originalFileSize, fa.FileSize )
        } )

    // 0 4K sectors to be updated
    [<Fact>]
    member _.UpdateBATEntries_001 () =
        VhdxTestFunc.CreateDynamicVHDXFileAndTest ( fun fa -> task {
            let! str = VhdxReader.ReadVhdx fa
            let logManager = VhdxLogManager( lun_me.zero, fa, str.ImmHeader, str.LoadedVarHeader )
            let requiredFileSize = 0x5000000UL
            do! logManager.UpdateBATEntries str [||] requiredFileSize
            Assert.StrictEqual( requiredFileSize, fa.FileSize )
            Assert.StrictEqual( Guid.Empty, logManager.VarHeader.LogGuid )
        } )

    [<Theory>]
    [<InlineData( 1, 1u )>]
    [<InlineData( 254, 254u )>]
    [<InlineData( 255, 1u )>]
    member _.UpdateBATEntries_002 ( updateCount : int32 ) ( expDescCount : uint32 ) =
        VhdxTestFunc.CreateDynamicVHDXFileAndTest ( fun fa -> task {
            let! str1 = VhdxReader.ReadVhdx fa

            let logManager = VhdxLogManager( lun_me.zero, fa, str1.ImmHeader, str1.LoadedVarHeader )
            let bat4k = str1.BAT.BATRegionOffset / 4096UL
            let sec4Ks = Array.init updateCount ( fun _ -> sec4k_me.ofUInt64 bat4k )
            let requiredFileSize = 0x5000000UL

            // Destroy the first 4 KB of the BAT area.
            let rndData = Array.zeroCreate<byte> 4096
            Random.Shared.NextBytes rndData
            do! fa.WriteArray str1.BAT.BATRegionOffset rndData

            do! logManager.UpdateBATEntries str1 sec4Ks requiredFileSize
            Assert.StrictEqual( requiredFileSize, fa.FileSize )

            // Verify that one entry has been recorded in the log.
            let! str2 = VhdxReader.ReadVhdx fa
            Assert.StrictEqual( 1, str2.Log.Length )
            Assert.StrictEqual( expDescCount, str2.Log.[0].DescriptorCount )
            Assert.StrictEqual( str1.BAT.Payloads.[0], str2.BAT.Payloads.[0] )

            do! logManager.Flush()

            let! str3 = VhdxReader.ReadVhdx fa
            Assert.StrictEqual( 0, str3.Log.Length )
            Assert.StrictEqual( str1.BAT.Payloads.[0], str3.BAT.Payloads.[0] )
        } )

    [<Theory>]
    [<InlineData( 128, 128 )>]
    [<InlineData( 129, 1 )>]
    member _.UpdateBATEntries_003 ( updateCount : int32 ) ( expDescCount : int32 ) =
        VhdxTestFunc.CreateDynamicVHDXFileAndTest ( fun fa -> task {
            let! str1 = VhdxReader.ReadVhdx fa

            let logManager = VhdxLogManager( lun_me.zero, fa, str1.ImmHeader, str1.LoadedVarHeader )
            let bat4k = str1.BAT.BATRegionOffset / 4096UL
            let sec4Ks = [| sec4k_me.ofUInt64 bat4k |]

            for i = 0 to updateCount - 1 do
                do! logManager.UpdateBATEntries str1 sec4Ks fa.FileSize

            // Verify that one entry has been recorded in the log.
            let! str2 = VhdxReader.ReadVhdx fa
            Assert.StrictEqual( expDescCount, str2.Log.Length )
            Assert.StrictEqual( 1u, str2.Log.[0].DescriptorCount )
            Assert.StrictEqual( str1.BAT.Payloads.[0], str2.BAT.Payloads.[0] )

            do! logManager.Flush()

            let! str3 = VhdxReader.ReadVhdx fa
            Assert.StrictEqual( 0, str3.Log.Length )
            Assert.StrictEqual( str1.BAT.Payloads.[0], str3.BAT.Payloads.[0] )
        } )

