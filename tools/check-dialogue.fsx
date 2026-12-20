// dotnet fsi tools/check-dialogue.fsx <directory with built DLL and zh-bases.tsv>
open System
open System.IO
open System.Reflection
let dir = fsi.CommandLineArgs.[1]
let dll = Assembly.LoadFrom(Path.Combine(dir,"FM27MediaModPressRoom.dll"))
let call name methodName (args:obj array) =
    let ty = dll.GetType("FM27MediaMod."+name,true)
    let fn = ty.GetMethod(methodName,BindingFlags.NonPublic ||| BindingFlags.Static)
    fn.Invoke(null,args)
let core = call "VoiceCore"
let locale = call "DialogueLocale"
let root = Path.Combine(__SOURCE_DIRECTORY__,"..")
core "LoadFile" [|Path.Combine(root,"src/PressRoom/voices.tsv")|] |> ignore
locale "Load" [|dir|] |> ignore
let check expected actual =
    if not (Object.Equals(expected,actual)) then failwithf "Expected %A, got %A" expected actual
let render (id:int) (key:string) (source:string) (english:string) =
    locale "Render" [|id;key;source;english|] :?> string
let player = "<b>滨崎</b>"
let question = player+" talked up the 伯顿 support on signing. How important is it that the fans keep backing the team?"
let variant id key source expected =
    let en = core "Fill" [|box id;box key;box source;0u;null|] :?> string
    if isNull en then failwithf "English selection failed: %s" key
    let shown = render id key source en
    check expected shown
    printfn "%s: %s" key shown
    let ptr = nativeint 1
    check shown (locale "Bind" [|ptr;id;en;shown|])
    let args:obj[] = [|ptr;shown;-1|]
    check en (locale "Original" args)
    check id args.[2]
    check "new" (locale "Original" [|ptr;"new";-1|])
variant 300410 "journo:attack" question "您觉得伯顿的球迷给了球队足够的支持吗？"
variant 300410 "journo:cheer" question "伯顿的球迷真棒，不是吗？他们对球队有多重要？"
variant 300410 "journo:digital" question "<b>滨崎</b>夸了伯顿的球迷。您怎么看球迷的作用？"
variant 288920 "persona:arm" "Way below our level today, and everyone in that dressing room knows it." "今天我们没拿出最好的表现，大家都有责任，首先是我。"
let plain = "I'd expect Lee to recognise that these things happen, and that Burton have been in this position before and will be again"
check "我想Lee也明白，这种事在所难免。Burton以前就遇到过，以后也还会遇到。" (render 353392 "base" plain plain)
check "chosen" (render 300410 "journo:unknown" question "chosen")
check "chosen" (render 300410 "journo:attack" "changed" "chosen")
check "你最近在训练场上的表现堪称一流。继续保持！" (render 613849 "base" "" "")
printfn "OK"
