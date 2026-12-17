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
            let immhd = { str.ImmHeader with LogLength = 16384u }
            let _ = VhdxLogManager( lun_me.zero, fa, immhd, str.LoadedVarHeader )
            ()
        } )

    [<Theory>]
    [<InlineData( 8192u, "The log area is too small." )>]
    [<InlineData( 16385u, "The log area length is not a multiple of 4 KB." )>]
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

