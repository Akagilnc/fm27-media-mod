// dotnet fsi zh-id.fsx <builder.dll> <languages.fmf> <Mod English.ltc> <new chinese.ltc>
// Copy zh-bases.tsv from the output directory beside the DLL and zh-CN.tsv.
open System
open System.IO
open System.Collections.Generic
open System.Reflection
let args = fsi.CommandLineArgs
let asm = Assembly.LoadFrom(args.[1])
let ty name = asm.GetType("FM27MediaMod.Builder."+name,true)
let archive = ty "FmfArchive"
let openArchive path = Activator.CreateInstance(archive,[|box path|])
let read a path = archive.GetMethod("Read",[|typeof<string>|]).Invoke(a,[|box path|]) :?> byte[]
let source = openArchive args.[2]
let paths = archive.GetField("Entries").GetValue(source) :?> System.Collections.IEnumerable
let zhPath = paths |> Seq.cast<obj> |> Seq.map(fun e -> e.GetType().GetField("Path").GetValue(e) :?> string) |> Seq.find(fun p -> p.EndsWith("/chinese.ltc"))
let zh = read source zhPath
let en = File.ReadAllBytes args.[3]
let rows bytes = (ty "Ltc").GetMethod("Read").Invoke(null,[|box bytes|]) :?> List<struct(int*int*string)>
let intAt (b:byte[]) (i:int) = BitConverter.ToInt32(b,i)
let tab b = intAt b 8 + 8
let headerLength b = 24 + intAt b 16
let entries b =
    let t = tab b
    [|for i in 0..intAt b t-1 -> (intAt b (t+4+i*8),intAt b (t+8+i*8))|]
let chunks b =
    let e = entries b
    let start i = if i=e.Length then tab b else (snd e.[i] &&& Int32.MaxValue)+8
    e |> Array.mapi(fun i (k,v) -> k,v &&& Int32.MinValue,ArraySegment<byte>(b,start i,start (i+1)-start i))
let ids = File.ReadLines(Path.Combine(__SOURCE_DIRECTORY__,"../data/zh-CN.tsv")) |> Seq.map (fun s -> int(s.Split('\t').[0])) |> Set.ofSeq
let idOf k = k &&& 0xffffff
let marker = (ty "LanguageBuilder").GetMethod("Marker", BindingFlags.Static ||| BindingFlags.NonPublic)
let tag i = marker.Invoke(null,[|box i|]) :?> string
let overlay = chunks en |> Array.filter(fun (k,_,_) -> ids.Contains(idOf k))
if (overlay |> Array.map(fun (k,_,_) -> idOf k) |> Set.ofArray) <> ids then failwith "missing IDs"
let keys = overlay |> Array.map(fun (k,_,_) -> k) |> Set.ofArray
let native = chunks zh |> Array.filter(fun (k,_,_) -> not(keys.Contains k))
let bases = ResizeArray<string>()
let utf = Text.UTF8Encoding(false,true)
let untag i (s:string) =
    let suffix = tag i
    if s.EndsWith(suffix,StringComparison.Ordinal) then s.Substring(0,s.Length-suffix.Length)
    elif s.Contains('\u2063') then failwithf "Unexpected marker %d" i
    else s
let buf = new MemoryStream()
let w = new BinaryWriter(buf)
w.Write(zh,0,headerLength zh)
let table = ResizeArray<int*int>()
for k,f,r in Array.append native overlay |> Array.sortBy(fun (k,_,_) -> idOf k,k) do
    table.Add(k,(int buf.Position-8) ||| f)
    if not(keys.Contains k) then w.Write(r.Array,r.Offset,r.Count)
    else
        let i = idOf k
        w.Write(r.[0])
        // Each gender form is a separate length-prefixed UTF-8 string.
        let mutable p = 1
        while p < r.Count do
            let len = intAt r.Array (r.Offset+p)
            if len < 0 || len > r.Count-p-4 then failwithf "Invalid form %d" i
            let s = utf.GetString(r.Array,r.Offset+p+4,len) |> untag i
            if s.Contains("[%") then bases.Add(string i+"\t"+s)
            let bytes = utf.GetBytes(s+tag i)
            w.Write(bytes.Length)
            w.Write(bytes)
            p <- p+4+len
let index = int buf.Position-8
w.Write(table.Count)
for k,v in table do
    w.Write(k)
    w.Write(v)
w.Write(0)
buf.Position <- 8L
w.Write(index)
let mixed = buf.ToArray()
let verify b =
    let entriesById = Dictionary<_,_>()
    for struct(i,f,s) in rows b do entriesById.Add((i,f),s)
    entriesById
let actual = verify mixed
for struct(i,f,s) in rows zh do
    if not(keys.Contains(i ||| ((f &&& 255) <<< 24))) && actual.[i,f]<>s then failwithf "Changed %d" i
for struct(i,f,s) in rows en do
    if ids.Contains i && actual.[i,f]<>untag i s + tag i then failwithf "Missing or unmarked %d" i
printfn "%d entries, %d marked IDs" actual.Count ids.Count
let sidecar = Path.Combine(Path.GetDirectoryName(args.[4]),"zh-bases.tsv")
let templates = new FileStream(sidecar,FileMode.CreateNew)
let stream = new FileStream(args.[4],FileMode.CreateNew)
templates.Write(utf.GetBytes(String.Join("\n",Seq.distinct bases)))
templates.Close()
stream.Write(mixed)
stream.Close()
