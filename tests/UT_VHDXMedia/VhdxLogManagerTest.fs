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

    [<Fact>]
    member _.UpdateBATEntries_Fail_002 () =
        VhdxTestFunc.CreateDynamicVHDXFileAndTest ( fun fa -> task {
            let! str = VhdxReader.ReadVhdx fa
            let logManager = VhdxLogManager( lun_me.zero, fa, str.ImmHeader, str.LoadedVarHeader )
            let originalFileSize = fa.FileSize

            let! ex =
                Assert.ThrowsAsync<VhdxMediaException>( fun () -> task {
                    do! logManager.UpdateBATEntries str [||] ( uint64 Int64.MaxValue + 1UL )
                } )
            Assert.StartsWith( "The required file size is excessive", ex.Message )
            Assert.StrictEqual( originalFileSize, fa.FileSize )

            let! str2 = VhdxReader.ReadVhdx fa
            Assert.StrictEqual( 0, str2.Log.Length )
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

    [<Theory>]
    [<InlineData( 255, 255 )>]
    [<InlineData( 256, 256 )>]
    [<InlineData( 257, 1 )>]
    member _.UpdateFileSize_001 ( updateCount : int32 ) ( expDescCount : int32 ) =
        VhdxTestFunc.CreateDynamicVHDXFileAndTest ( fun fa -> task {
            let! str = VhdxReader.ReadVhdx fa
            let logManager = VhdxLogManager( lun_me.zero, fa, str.ImmHeader, str.LoadedVarHeader )
            let requiredFileSize = 0x5000000UL

            for i = 0 to updateCount - 1 do
                do! logManager.UpdateFileSize str requiredFileSize

            Assert.StrictEqual( requiredFileSize, fa.FileSize )
            let! str2 = VhdxReader.ReadVhdx fa
            Assert.StrictEqual( expDescCount, str2.Log.Length )
            str2.Log
            |> List.iter ( fun itr ->
                Assert.StrictEqual( 0u, itr.DescriptorCount )
                Assert.StrictEqual( requiredFileSize, itr.LastFileOffset )
            )
            Assert.NotStrictEqual( Guid.Empty, logManager.VarHeader.LogGuid )

            do! logManager.Flush()

            let! str3 = VhdxReader.ReadVhdx fa
            Assert.StrictEqual( 0, str3.Log.Length )
            Assert.StrictEqual( requiredFileSize, fa.FileSize )
            Assert.StrictEqual( Guid.Empty, logManager.VarHeader.LogGuid )
        } )

    [<Fact>]
    member _.UpdateFileSize_Fail_001 () =
        VhdxTestFunc.CreateDynamicVHDXFileAndTest ( fun fa -> task {
            let! str = VhdxReader.ReadVhdx fa
            let logManager = VhdxLogManager( lun_me.zero, fa, str.ImmHeader, str.LoadedVarHeader )
            let originalFileSize = fa.FileSize

            let! ex =
                Assert.ThrowsAsync<VhdxMediaException>( fun () -> task {
                    do! logManager.UpdateFileSize str ( uint64 Int64.MaxValue + 1UL )
                } )
            Assert.StartsWith( "The required file size is excessive", ex.Message )
            Assert.StrictEqual( originalFileSize, fa.FileSize )

            let! str2 = VhdxReader.ReadVhdx fa
            Assert.StrictEqual( 0, str2.Log.Length )
        } )

    [<Fact>]
    member _.UpdateGenericStructesData_Fail_001 () =
        VhdxTestFunc.CreateDynamicVHDXFileAndTest ( fun fa -> task {
            let! str = VhdxReader.ReadVhdx fa
            let logManager = VhdxLogManager( lun_me.zero, fa, str.ImmHeader, str.LoadedVarHeader )
            let originalFileSize = fa.FileSize
            let outOfRangeSector = sec4k_me.ofUInt64 ( originalFileSize / 4096UL )
            let updateData = Array.zeroCreate<byte> 4096

            let! ex =
                Assert.ThrowsAsync<VhdxMediaException>( fun () -> task {
                    do! logManager.UpdateGenericStructesData str [| struct( outOfRangeSector, ArraySegment<byte>( updateData ) ) |]
                } )
            Assert.StartsWith( "Out of range 4K sector number", ex.Message )
            Assert.StrictEqual( originalFileSize, fa.FileSize )
            let! str2 = VhdxReader.ReadVhdx fa
            Assert.StrictEqual( 0, str2.Log.Length )
        } )

    [<Theory>]
    [<InlineData( 0 )>]
    [<InlineData( 4095 )>]
    [<InlineData( 4097 )>]
    member _.UpdateGenericStructesData_Fail_002 ( length : int32 ) =
        VhdxTestFunc.CreateDynamicVHDXFileAndTest ( fun fa -> task {
            let! str = VhdxReader.ReadVhdx fa
            let logManager = VhdxLogManager( lun_me.zero, fa, str.ImmHeader, str.LoadedVarHeader )
            let originalFileSize = fa.FileSize
            let sector = sec4k_me.ofUInt64 1UL
            let invalidData = Array.zeroCreate<byte> length

            let! ex =
                Assert.ThrowsAsync<VhdxMediaException>( fun () -> task {
                    do! logManager.UpdateGenericStructesData str [| struct( sector, ArraySegment<byte>( invalidData ) ) |]
                } )
            Assert.StartsWith( "Unexpected update data length", ex.Message )
            Assert.StrictEqual( originalFileSize, fa.FileSize )
            let! str2 = VhdxReader.ReadVhdx fa
            Assert.StrictEqual( 0, str2.Log.Length )
        } )

    [<Fact>]
    member _.UpdateGenericStructesData_001 () =
        VhdxTestFunc.CreateDynamicVHDXFileAndTest ( fun fa -> task {
            let! str = VhdxReader.ReadVhdx fa
            let logManager = VhdxLogManager( lun_me.zero, fa, str.ImmHeader, str.LoadedVarHeader )
            let originalFileSize = fa.FileSize

            do! logManager.UpdateGenericStructesData str [||]

            Assert.StrictEqual( originalFileSize, fa.FileSize )
            Assert.StrictEqual( Guid.Empty, logManager.VarHeader.LogGuid )
            let! str2 = VhdxReader.ReadVhdx fa
            Assert.StrictEqual( 0, str2.Log.Length )
        } )

    [<Fact>]
    member _.UpdateGenericStructesData_002 () =
        VhdxTestFunc.CreateDynamicVHDXFileAndTest ( fun fa -> task {
            let rndFileName = Path.GetTempFileName()
            try
                // Allocate payload block and write random data to the VHDX file.
                GlbFunc.CreateRandomFile rndFileName 0x100000L
                do! VhdxWriter.Write fa rndFileName blkcnt_me.zero64
                let lodFileSizse = fa.FileSize

                // Write update data to the log.
                let! str = VhdxReader.ReadVhdx fa
                let logManager = VhdxLogManager( lun_me.zero, fa, str.ImmHeader, str.LoadedVarHeader )
                let sector = str.BAT.Payloads.[0].FileOffset / 4096UL |> sec4k_me.ofUInt64
                let updateData = Array.init<byte> 4096 ( fun _ -> Random.Shared.Next() |> byte )
                do! logManager.UpdateGenericStructesData str [| struct( sector, ArraySegment<byte>( updateData ) ) |]
                Assert.StrictEqual( lodFileSizse, fa.FileSize )

                let! str2 = VhdxReader.ReadVhdx fa
                Assert.StrictEqual( 1, str2.Log.Length )
                Assert.StrictEqual( 1u, str2.Log.[0].DescriptorCount )
                match str2.Log.[0].Descriptors.[0] with
                | LogDescriptor.Data descriptor ->
                    Assert.StrictEqual( str.BAT.Payloads.[0].FileOffset, descriptor.FileOffset )
                    Assert.True( ( updateData.[0 .. 7] |> Array.forall2 ( fun expected actual -> expected = actual ) descriptor.LeadingBytes ) )
                    Assert.True( ( updateData.[4092 .. 4095] |> Array.forall2 ( fun expected actual -> expected = actual ) descriptor.TrailingBytes ) )
                | LogDescriptor.Zero _ -> Assert.True false

                do! logManager.Flush()

                let actualData = Array.zeroCreate<byte> 4096
                do! fa.ReadArray str.BAT.Payloads.[0].FileOffset actualData
                Assert.True( ( updateData |> Array.forall2 ( fun expected actual -> expected = actual ) actualData ) )

                let! str3 = VhdxReader.ReadVhdx fa
                Assert.StrictEqual( 0, str3.Log.Length )
                Assert.StrictEqual( Guid.Empty, logManager.VarHeader.LogGuid )

            finally
                GlbFunc.DeleteFile rndFileName
        } )

    [<Theory>]
    [<InlineData( 252, 252 )>]
    [<InlineData( 253, 253 )>]
    [<InlineData( 254, 254 )>]
    member _.UpdateGenericStructesData_003 ( updateCount : int32 ) ( expDescriptorCount : int32 ) =
        VhdxTestFunc.CreateDynamicVHDXFileAndTest ( fun fa -> task {
            let! str = VhdxReader.ReadVhdx fa
            let logManager = VhdxLogManager( lun_me.zero, fa, str.ImmHeader, str.LoadedVarHeader )
            let updateData = Array.create<byte> 4096 0x5Auy
            let bat4k = str.BAT.BATRegionOffset / 4096UL
            let sec4Ks =
                Array.init updateCount ( fun i ->
                    struct ( sec4k_me.ofUInt64 ( bat4k + uint64 i ), ArraySegment<byte>( updateData ) )
                )

            do! logManager.UpdateGenericStructesData str sec4Ks

            let! str2 = VhdxReader.ReadVhdx fa
            Assert.StrictEqual( 1, str2.Log.Length )
            Assert.StrictEqual( uint32 expDescriptorCount, str2.Log.[0].DescriptorCount )
        } )

    [<Theory>]
    [<InlineData( 253 )>]
    [<InlineData( 254 )>]
    member _.UpdateGenericStructesData_004 ( updateCount : int32 ) =
        VhdxTestFunc.CreateDynamicVHDXFileAndTest ( fun fa -> task {
            let rndFileName = Path.GetTempFileName()
            try
                // Allocate payload block and write random data to the VHDX file.
                GlbFunc.CreateRandomFile rndFileName 0x100000L
                do! VhdxWriter.Write fa rndFileName blkcnt_me.zero64

                // Write update data to the log.
                let! str = VhdxReader.ReadVhdx fa
                let logManager = VhdxLogManager( lun_me.zero, fa, str.ImmHeader, str.LoadedVarHeader )
                let updateData = Array.init<byte> 4096 ( fun _ -> Random.Shared.Next() |> byte )
                let sec4Ks =
                    Array.init updateCount ( fun i ->
                        let s = str.BAT.Payloads.[0].FileOffset / 4096UL |> sec4k_me.ofUInt64
                        struct ( s, ArraySegment<byte>( updateData ) )
                    )
                do! logManager.UpdateGenericStructesData str sec4Ks

                // Check that it has not been flushed.
                let! str2 = VhdxReader.ReadVhdx fa
                Assert.StrictEqual( 1, str2.Log.Length )
                Assert.StrictEqual( uint32 updateCount, str2.Log.[0].DescriptorCount )

                // Append to the log once more
                let updateData2 = Array.init<byte> 4096 ( fun _ -> Random.Shared.Next() |> byte )
                let sec4Ks2 = [|
                    let s = str.BAT.Payloads.[0].FileOffset / 4096UL + 1UL |> sec4k_me.ofUInt64
                    struct ( s, ArraySegment<byte>( updateData2 ) )
                |]
                do! logManager.UpdateGenericStructesData str sec4Ks2

                // Confirm that the previously appended log has been flushed.
                let! str3 = VhdxReader.ReadVhdx fa
                Assert.StrictEqual( 1, str3.Log.Length )
                Assert.StrictEqual( 1u, str3.Log.[0].DescriptorCount )

                let flushedData = Array.zeroCreate<byte> 4096
                do! fa.ReadArray str.BAT.Payloads.[0].FileOffset flushedData
                Assert.True(( updateData = flushedData ))
                Assert.NotStrictEqual( Guid.Empty, logManager.VarHeader.LogGuid )

                do! logManager.Flush()

                let flushedData2 = Array.zeroCreate<byte> 4096
                do! fa.ReadArray ( str.BAT.Payloads.[0].FileOffset + 4096UL ) flushedData2
                Assert.True(( updateData2 = flushedData2 ))
            finally
                GlbFunc.DeleteFile rndFileName
        } )

    [<Fact>]
    member _.Flush_001 () =
        VhdxTestFunc.CreateDynamicVHDXFileAndTest ( fun fa -> task {
            let! str = VhdxReader.ReadVhdx fa
            Assert.Empty str.Log
            let logManager = VhdxLogManager( lun_me.zero, fa, str.ImmHeader, str.LoadedVarHeader )
            let originalHeader = logManager.VarHeader

            do! logManager.Flush()
            Assert.StrictEqual( originalHeader, logManager.VarHeader )
            let! str2 = VhdxReader.ReadVhdx fa
            Assert.Empty str2.Log
            Assert.True(( str.BAT = str2.BAT ))
            Assert.StrictEqual( str.LoadedVarHeader, str2.LoadedVarHeader )

            do! logManager.Flush()
            Assert.StrictEqual( originalHeader, logManager.VarHeader )
            let! str3 = VhdxReader.ReadVhdx fa
            Assert.Empty str3.Log
            Assert.True(( str.BAT = str3.BAT ))
            Assert.StrictEqual( str.LoadedVarHeader, str3.LoadedVarHeader )
        } )

    [<Fact>]
    member _.FlushUnresolvedLogs_001 () =
        VhdxTestFunc.CreateDynamicVHDXFileAndTest ( fun fa -> task {
            let! str = VhdxReader.ReadVhdx fa
            let logManager = VhdxLogManager( lun_me.zero, fa, str.ImmHeader, str.LoadedVarHeader )
            let originalHeader = logManager.VarHeader

            let! result = logManager.FlushUnresolvedLogs str

            Assert.True(( str = result ))
            Assert.Empty result.Log
            Assert.StrictEqual( str.LoadedVarHeader, result.LoadedVarHeader )
            Assert.StrictEqual( originalHeader, logManager.VarHeader )
        } )

    [<Fact>]
    member _.FlushUnresolvedLogs_002 () =
        VhdxTestFunc.CreateDynamicVHDXFileAndTest ( fun fa -> task {
            let rndFileName = Path.GetTempFileName()
            try
                // Allocate the first payload block and write random data to the payload.
                GlbFunc.CreateRandomFile rndFileName 0x100000L
                do! VhdxWriter.Write fa rndFileName blkcnt_me.zero64

                // Generate unresolved log data.
                let! str = VhdxReader.ReadVhdx fa
                let logManager = VhdxLogManager( lun_me.zero, fa, str.ImmHeader, str.LoadedVarHeader )
                let sector = str.BAT.Payloads.[0].FileOffset / 4096UL |> sec4k_me.ofUInt64
                let updateData = Array.create<byte> 4096 0xA5uy
                do! logManager.UpdateGenericStructesData str [| struct( sector, ArraySegment<byte>( updateData ) ) |]

                let! unresolved = VhdxReader.ReadVhdx fa
                Assert.StrictEqual( 1, unresolved.Log.Length )

                // flush
                let! result = logManager.FlushUnresolvedLogs unresolved

                Assert.Empty result.Log
                Assert.True(( result.LoadedVarHeader.SequenceNumber > unresolved.LoadedVarHeader.SequenceNumber ))
                Assert.StrictEqual( result.LoadedVarHeader, logManager.VarHeader )
                Assert.StrictEqual( Guid.Empty, result.LoadedVarHeader.LogGuid )

                let! afterFlush = VhdxReader.ReadVhdx fa
                Assert.Empty afterFlush.Log
                Assert.StrictEqual( Guid.Empty, afterFlush.LoadedVarHeader.LogGuid )

                let actualData = Array.zeroCreate<byte> 4096
                do! fa.ReadArray str.BAT.Payloads.[0].FileOffset actualData
                Assert.True(( updateData |> Array.forall2 ( fun expected actual -> expected = actual ) actualData ))
            finally
                GlbFunc.DeleteFile rndFileName
        } )

    [<Fact>]
    member _.FlushUnresolvedLogs_Fail_001 () =
        VhdxTestFunc.CreateDynamicVHDXFileAndTest ( fun fa -> task {
            let! str = VhdxReader.ReadVhdx fa
            let logManager = VhdxLogManager( lun_me.zero, fa, str.ImmHeader, str.LoadedVarHeader )
            let originalHeader = logManager.VarHeader
            let invalidLogEntry : LogEntry = {
                Signature = 0u;
                Checksum = 0u;
                EntryLength = 4096u;
                Tail = 0u;
                SequenceNumber = str.LoadedVarHeader.SequenceNumber;
                DescriptorCount = 0u;
                LogGuid = Guid.NewGuid();
                FlushedFileOffset = fa.FileSize;
                LastFileOffset = 0x8000000000000000UL;
                Descriptors = List.empty;
                DataSectors = List.empty;
            }
            let structures = { str with Log = [ invalidLogEntry ] }

            let! ex =
                Assert.ThrowsAsync<ArgumentOutOfRangeException>( fun () ->
                    logManager.FlushUnresolvedLogs structures
                )

            Assert.Contains( "The size value is excessive.", ex.Message )
            Assert.StrictEqual( originalHeader, logManager.VarHeader )
        } )

    static member m_ClearUnreferencedSB_001_data : obj[][] = [|
        [| BatEntryStatePB.PayloadNotPresent;       0xA5uy; 0x00uy; true;  |]
        [| BatEntryStatePB.PayloadNotPresent;       0x00uy; 0x00uy; false; |]
        [| BatEntryStatePB.PayloadUndefined;        0xA5uy; 0x00uy; true;  |]
        [| BatEntryStatePB.PayloadUndefined;        0x00uy; 0x00uy; false; |]
        [| BatEntryStatePB.PayloadZero;             0xA5uy; 0xFFuy; true;  |]
        [| BatEntryStatePB.PayloadZero;             0xFFuy; 0xFFuy; false; |]
        [| BatEntryStatePB.PayloadUnapped;          0xA5uy; 0x00uy; true;  |]
        [| BatEntryStatePB.PayloadUnapped;          0x00uy; 0x00uy; false; |]
        [| BatEntryStatePB.PayloadFullyPresent;     0xA5uy; 0xFFuy; true;  |]
        [| BatEntryStatePB.PayloadFullyPresent;     0xFFuy; 0xFFuy; false; |]
        [| BatEntryStatePB.PayloadPartiallyPresent; 0xA5uy; 0xA5uy; false; |]
        [| BatEntryStatePB.PayloadPartiallyPresent; 0xFFuy; 0xFFuy; false; |]
    |]

    [<Theory>]
    [<MemberData( "m_ClearUnreferencedSB_001_data" )>]
    member _.ClearUnreferencedSB_001 ( pbs : BatEntryStatePB ) ( initsb : byte ) ( expsb : byte ) ( upflg : bool ) =
        VhdxTestFunc.CreateDifferencingVHDXFileAndTest 0x4000000UL Blocksize.BS_512 0x100000u 0x100000u ( fun _ fa -> task {
            let! str = VhdxReader.ReadVhdx fa
            let logManager = VhdxLogManager( lun_me.zero, fa, str.ImmHeader, str.LoadedVarHeader )
            let loadedSeq = str.LoadedVarHeader.SequenceNumber

            // Change the status of payload block 0.
            // Set everything else to PartiallyPresent.
            for i = 0 to str.BAT.Payloads.Length - 1 do
                str.BAT.Payloads.[i] <- { str.BAT.Payloads.[i] with State = BatEntryStatePB.PayloadPartiallyPresent }
            str.BAT.Payloads.[0] <- { str.BAT.Payloads.[0] with State = pbs }
            for j = 0 to 255 do
                str.BAT.SectorBitmap.[0].Bitmap.[j] <- initsb

            do! logManager.ClearUnreferencedSB str

            for j = 0 to 255 do
                Assert.StrictEqual( expsb, str.BAT.SectorBitmap.[0].Bitmap.[j] )

            if upflg then
                Assert.StrictEqual( loadedSeq + 5UL, logManager.VarHeader.SequenceNumber )
                Assert.StrictEqual( Guid.Empty, logManager.VarHeader.LogGuid )
                let buf = Array.zeroCreate<byte> 4096
                do! fa.ReadArray str.BAT.SectorBitmap.[0].FileOffset buf
                for j = 0 to 255 do
                    Assert.StrictEqual( expsb, buf.[j] )
            else
                Assert.StrictEqual( loadedSeq + 1UL, logManager.VarHeader.SequenceNumber )
                Assert.StrictEqual( Guid.Empty, logManager.VarHeader.LogGuid )
                let buf = Array.zeroCreate<byte> 4096
                do! fa.ReadArray str.BAT.SectorBitmap.[0].FileOffset buf
                for j = 0 to 255 do
                    Assert.StrictEqual( 0x00uy, buf.[j] )
        } )

    [<Fact>]
    member _.ClearUnreferencedSB_Fail_001 () =
        VhdxTestFunc.CreateDynamicVHDXFileAndTest ( fun fa -> task {
            let! str = VhdxReader.ReadVhdx fa
            let logManager = VhdxLogManager( lun_me.zero, fa, str.ImmHeader, str.LoadedVarHeader )
            let! ex =
                Assert.ThrowsAsync<VhdxMediaException>( fun () ->
                    logManager.ClearUnreferencedSB str
                )
            Assert.StartsWith( "The sector bitmap cannot be updated unless it is a differencing VHDX file", ex.Message )
            Assert.StrictEqual( str.LoadedVarHeader.SequenceNumber + 1UL, logManager.VarHeader.SequenceNumber )
        } )

