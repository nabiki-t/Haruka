//=============================================================================
// Haruka Software Storage.
// VhdxToRaw.fs : Implement a function to extract the contents of a VHDX file as raw data.
// 

//=============================================================================
// Namespace declaration

namespace Haruka.Media.VhdxUtil

//=============================================================================
// Import declaration

open System
open System.Text
open System.IO
open System.Threading.Tasks

open Haruka.Constants
open Haruka.Commons

//=============================================================================
// Class implementation

/// Convert VHDX file to raw file.
type VhdxToRaw() =

    /// <summary>
    ///  Output the values ​​of a byte array in hexadecimal notation.
    /// </summary>
    /// <param name="outfile">
    ///  THe output file stream.
    /// </param>
    /// <param name="v">
    ///  Bytes data.
    /// </param>
    /// <param name="digits">
    ///  Specify the number of digits after which a line break should be inserted.
    /// </param>
    /// <param name="n">
    ///  Specify the digit position from which to begin output.
    /// </param>
    static member OutputByHexdump ( outfile : FileStream ) ( v : byte[] ) ( digits : uint64 ) ( n : uint64 ) : unit =
        if digits = 0UL then
            raise ( ArgumentOutOfRangeException( "digits", "The number of digits must be greater than zero" ) )

        let sb = StringBuilder()
        for i = 0 to v.Length - 1 do
            let p = uint64 i + n
            let f = p % digits
            if f = 0UL then
                sb.AppendFormat( "{0:X16}  {1:X2} ", p, v.[i] ) |> ignore
                if digits = 1UL then
                    sb.Append( Environment.NewLine ) |> ignore
            elif f = digits - 1UL then
                sb.AppendFormat( "{0:X2}{1}", v.[i], Environment.NewLine ) |> ignore
            else
                sb.AppendFormat( "{0:X2} ", v.[i] ) |> ignore
        let b = System.Text.Encoding.UTF8.GetBytes( sb.ToString() )
        outfile.Write b

    /// <summary>
    ///  Convert VHDX file to raw file.
    /// </summary>
    /// <param name="inputPath">
    ///  Input VHDX file path name.
    /// </param>
    /// <param name="outputPath">
    ///  Output RAW file path name.
    /// </param>
    /// <param name="outputPath">
    ///  When outputting as a hexadecimal dump, specify the number of digits..
    /// </param>
    static member Convert ( fa : FileAccessor ) ( outputPath : string ) ( hexdump : uint64 option ) : Task =
        task {

            // Read VHDX file structures and open files.
            let! allStructures = VhdxReader.ReadAllStructures fa
            let vFiles, vMD = allStructures |> Array.unzip
            if vFiles.Length <= 0 then
                raise <| VhdxMediaException( "Missing input files." )

            File.Delete outputPath
            use outfile = new FileStream( outputPath, FileMode.Create, FileAccess.Write, FileShare.None )

            let cidx = vFiles.Length - 1
            let curstr = vMD.[cidx]
            let hasParent = curstr.VDI.HasParent
            let pbBlockSize = curstr.VDI.PayloadBlockSize
            let blockSize = curstr.VDI.LogicalSectorSize |> Blocksize.toUInt32
            let readPBBuf = Array.zeroCreate<byte>( int32 pbBlockSize )
            let readSecBuf = Array.zeroCreate<byte>( blockSize |> int32 )

            // Calculate number of sectors in a payload block.
            let secCntInPB = pbBlockSize / ( blockSize ) |> int32

            for pbIdx = 0 to curstr.BAT.Payloads.Length - 1 do

                let pbItr = curstr.BAT.Payloads.[ pbIdx ]
                if pbItr.State = BatEntryStatePB.PayloadFullyPresent then

                    // All data is recorded in the input file.
                    do! vFiles.[cidx].ReadArrayWithPseudoLimit curstr.LastFileSize_AtLoaded pbItr.FileOffset readPBBuf
                    match hexdump with
                    | Some x ->
                        VhdxToRaw.OutputByHexdump outfile readPBBuf x ( uint64 pbIdx * uint64 pbBlockSize )
                    | None ->
                        outfile.Write( readPBBuf )

                elif pbItr.State = BatEntryStatePB.PayloadPartiallyPresent ||
                        ( pbItr.State = BatEntryStatePB.PayloadNotPresent && hasParent ) then

                    // The sector bitmap needs to be inspected.
                    for secIdxInPB = 0 to secCntInPB - 1 do
                        let lba = uint64 ( pbIdx * secCntInPB + secIdxInPB ) |> blkcnt_me.ofUInt64
                        match VhdxCommons.ResolvLBA lba vMD with
                        | ValueSome( struct( fsidx2, fpos ) ) ->
                            do! vFiles.[fsidx2].ReadArrayWithPseudoLimit vMD.[fsidx2].LastFileSize_AtLoaded fpos readSecBuf
                        | _ ->
                            Span( readSecBuf ).Clear()
                        match hexdump with
                        | Some x ->
                            VhdxToRaw.OutputByHexdump outfile readSecBuf x ( uint64 lba * uint64 blockSize )
                        | None ->
                            outfile.Write( readSecBuf )

                else
                    // Assume that all values ​​are 0.
                    match hexdump with
                    | Some x ->
                        Span( readPBBuf ).Clear()
                        VhdxToRaw.OutputByHexdump outfile readPBBuf x ( uint64 pbIdx * uint64 pbBlockSize )
                    | None ->
                        let nextPos = outfile.Position + ( int64 pbBlockSize )
                        outfile.Seek( nextPos, SeekOrigin.Begin ) |> ignore
                        outfile.SetLength nextPos

            vFiles |> Array.iter ( fun itr -> itr.Close() )
            outfile.Flush()
            outfile.Close()
        }

    /// <summary>
    ///  Compare the contents of two RAW files.
    /// </summary>
    /// <param name="fname1">
    ///  RAW file 1.
    /// </param>
    /// <param name="fname2">
    ///  RAW file 2.
    /// </param>
    /// <returns>
    ///  Returns true if the contents match, or false otherwise.
    /// </returns>
    static member CompareRAW_RAW ( fname1 : string ) ( fname2 : string ) : bool =
        use fs1 = File.OpenRead fname1
        use fs2 = File.OpenRead fname2
        if fs1.Length <> fs2.Length then
            false
        else
            let buf1 = Array.zeroCreate<byte> 1048576
            let buf2 = Array.zeroCreate<byte> 1048576
            let rec loop ( pos : int64 ) =
                if pos < fs1.Length then
                    let wlen = min 1048576L ( fs1.Length - pos ) |> int
                    fs1.ReadExactly( buf1.AsSpan( 0, wlen ) )
                    fs2.ReadExactly( buf2.AsSpan( 0, wlen ) )
                    if not ( MemoryExtensions.SequenceEqual( buf1.AsSpan( 0, wlen ), buf2.AsSpan( 0, wlen ) ) ) then
                        false
                    else
                        loop ( pos + int64 wlen )
                else
                    true
            loop 0L

    /// <summary>
    ///  Compare the contents of VHDX file and RAW file.
    /// </summary>
    /// <param name="fa">
    ///  VHDX file 1.
    /// </param>
    /// <param name="fname2">
    ///  RAW file 2.
    /// </param>
    /// <returns>
    ///  Returns true if the contents match, or false otherwise.
    /// </returns>
    static member CompareVHDX_RAW ( fa : FileAccessor ) ( fname2 : string ) : Task<bool> =
        task {
            let! allVHDXMetadata = VhdxReader.ReadAllStructures fa
            let vfiles, metadatas =
                allVHDXMetadata
                |> Array.unzip

            try
                use fs2 = File.OpenRead fname2
                let sectorSize = metadatas.[0].VDI.LogicalSectorSize |> Blocksize.toUInt64 |> int32
                let virtualDiskSize = metadatas.[0].VDI.VirtualDiskSize
                let sectorCount = Functions.CalcBlockCount64 virtualDiskSize metadatas.[0].VDI.LogicalSectorSize
                if fs2.Length <> int64 virtualDiskSize then
                    return false
                else
                    let buf1 = Array.zeroCreate<byte> sectorSize
                    let buf2 = Array.zeroCreate<byte> sectorSize

                    let ps = PseudoSeq< BLKCNT64_T > blkcnt_me.zero64
                    for cnt in ps do
                        if cnt < sectorCount then
                            fs2.ReadExactly buf2
                            match VhdxCommons.ResolvLBA cnt metadatas with
                            | ValueSome ( struct( fileidx, offset ) ) ->
                                do! vfiles.[ fileidx ].ReadArrayWithPseudoLimit metadatas.[ fileidx ].LastFileSize_AtLoaded offset buf1
                            | ValueNone ->
                                Span( buf1 ).Clear()
                            if not ( MemoryExtensions.SequenceEqual( buf1.AsSpan(), buf2.AsSpan() ) ) then
                                ps.Break cnt
                            else
                                ps.Continue( blkcnt_me.Incr cnt )
                        else
                            ps.Break cnt
                    return ( ValueOption.get ps.LastValue = sectorCount )
            finally
                vfiles
                |> Array.iter _.Close()
        }
           
    /// <summary>
    ///  Compare the contents of two VHDX files.
    /// </summary>
    /// <param name="fa1">
    ///  VHDX file 1.
    /// </param>
    /// <param name="fa2">
    ///  VHDX file 2.
    /// </param>
    /// <returns>
    ///  Returns true if the contents match, or false otherwise.
    /// </returns>
    static member CompareVHDX_VHDX ( fa1 : FileAccessor ) ( fa2 : FileAccessor ) : Task<bool> =
        task {
            // read metadata for fname1
            let! allVHDXMetadata1 = VhdxReader.ReadAllStructures fa1
            let vfiles1, metadatas1 = allVHDXMetadata1 |> Array.unzip
            try
                // read metadata for fname2
                let! allVHDXMetadata2 = VhdxReader.ReadAllStructures fa2
                let vfiles2, metadatas2 = allVHDXMetadata2 |> Array.unzip
                try
                    let sectorSize1 = metadatas1.[0].VDI.LogicalSectorSize |> Blocksize.toUInt64 |> int32
                    let virtualDiskSize1 = metadatas1.[0].VDI.VirtualDiskSize
                    let sectorSize2 = metadatas2.[0].VDI.LogicalSectorSize |> Blocksize.toUInt64 |> int32
                    let virtualDiskSize2 = metadatas2.[0].VDI.VirtualDiskSize
                    let sectorCount = Functions.CalcBlockCount64 virtualDiskSize1 metadatas1.[0].VDI.LogicalSectorSize

                    if sectorSize1 <> sectorSize2 || virtualDiskSize1 <> virtualDiskSize2 then
                        // sector size or disk size mismatch.
                        return false
                    else
                        let buf1 = Array.zeroCreate<byte> sectorSize1
                        let buf2 = Array.zeroCreate<byte> sectorSize1

                        let ps = PseudoSeq< BLKCNT64_T > blkcnt_me.zero64
                        for cnt in ps do
                            if cnt < sectorCount then

                                // read file1
                                match VhdxCommons.ResolvLBA cnt metadatas1 with
                                | ValueSome ( struct( fileidx1, offset1 ) ) ->
                                    do! vfiles1.[ fileidx1 ].ReadWithPseudoLimit metadatas1.[ fileidx1 ].LastFileSize_AtLoaded offset1 ( ArraySegment buf1 )
                                | ValueNone ->
                                    Span( buf1 ).Clear()

                                // read file2
                                match VhdxCommons.ResolvLBA cnt metadatas2 with
                                | ValueSome ( struct( fileidx2, offset2 ) ) ->
                                    do! vfiles2.[ fileidx2 ].ReadWithPseudoLimit metadatas2.[ fileidx2 ].LastFileSize_AtLoaded offset2 ( ArraySegment buf2 )
                                | ValueNone ->
                                    Span( buf2 ).Clear()

                                if not ( MemoryExtensions.SequenceEqual( buf1.AsSpan(), buf2.AsSpan() ) ) then
                                    ps.Break cnt
                                else
                                    ps.Continue( blkcnt_me.Incr cnt )
                            else
                                ps.Break cnt
                        return ( ValueOption.get ps.LastValue = sectorCount )

                finally
                    vfiles2
                    |> Array.iter _.Close()
            finally
                vfiles1
                |> Array.iter _.Close()
        }
