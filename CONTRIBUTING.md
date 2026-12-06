# Đóng góp vào Serializables

Tác giả và reviewer đọc [luật RiseOn revision 1](https://github.com/riseongamestudio/upm/blob/45feac4f52a3f63e483c3202855e504810ba4ef8/CONTRIBUTING.md). Người bảo trì pin launcher, lint và release tại cùng SHA `45feac4f52a3f63e483c3202855e504810ba4ef8`; chỉ cập nhật SHA và digest sau khi review diff tooling.

Tác giả dùng Python 3.11+, gọi `python tools/riseon.py bootstrap`, rồi cài requirements ở đường dẫn lệnh trả về. Launcher kiểm SHA/digest trước khi chạy; người có clone UPM đúng revision có thể dùng `--tooling-root <clone-upm>`. Người tích hợp kiểm bootstrap từ bản chép mới không có cache và kiểm pin có trên remote trước khi nghiệm thu CI.

```text
python tools/riseon.py check --all --worktree --repository riseongamestudio/Serializables
python tools/riseon.py check --all --ref HEAD --repository riseongamestudio/Serializables
```

Tác giả ghi hành vi và migration trong `[Unreleased]`, kiểm link, dependency, bytes C# BOM/CRLF/không newline cuối và giữ GUID hiện có. Reviewer kiểm log Unity không Odin và có Odin Editor/Android/iOS trên [sandbox mới](https://github.com/riseongamestudio/upm/blob/45feac4f52a3f63e483c3202855e504810ba4ef8/docs/sandbox.md); người sửa UI/native bổ sung ảnh, thao tác hoặc build/thiết bị đúng mục tiêu. Lint không thay các phép kiểm này.

Người phát hành làm theo [quy trình release](https://github.com/riseongamestudio/upm/blob/45feac4f52a3f63e483c3202855e504810ba4ef8/docs/standards/release.md); commit code trước, kiểm closure dependency và dùng dry-run trước thao tác remote được chủ dự án cho phép. Workflow lint chỉ đọc repo, không nhận secret. Archive loại launcher, workflow và cấu hình tooling bằng export-ignore.


Người bảo trì kiểm policy managed reference với Odin đã cài, Utils source local
và Unity 6000.3; runner tạo project thử dưới `D:/Temp`, timeout 300 giây mỗi lần
chạy, kiểm PropertyTree/picker/menu/Undo/save-reload và compile consumer Android/iOS:

```text
python tools/test_reference_policy.py --workdir D:/Temp/reference-policy --odin <Sirenix-folder> --unity <Unity.exe> --utils <Utils/Core> --player
```

Reviewer đọc `policy-results.txt`, `picker-results.txt`, `player-results.txt`, log
và receipt trong thư mục thử. Fixture kiểm cả type chỉ có constructor nhận tham
số và bridge mở cửa sổ `ChoiceSearchWindow` thật. Harness batchmode cấp bounds
cho Odin và kích hoạt selector trong active chain, rồi gọi callback của chính
cửa sổ; đây chưa phải thao tác chuột hay nghiệm thu layout Inspector. Người
nghiệm thu vẫn cần thử gesture và layout trong Inspector tương tác.


Người bảo trì kiểm SerType bằng EditMode/PlayMode, compile Android/iOS và build
Android IL2CPP High stripping trên project rút gọn chép từ sandbox có Odin:

```text
python tools/test_sertype.py --workdir D:/Temp/SerTypeCheck --sandbox D:/Unity/Projects/PackageSandbox --utils D:/Unity/Projects/Utils/Core --unity "C:/Program Files/Unity/Hub/Editor/6000.3.19f1/Editor/Unity.exe" --build
```

Runner yêu cầu output mới, giữ XML test/log/receipt và APK ngoài repo. Reviewer
đối chiếu `Library/SerType/link.xml`, DLL trong ManagedStripped và mã C++ IL2CPP:
`OnlyViaSerType`, `OnlyViaPackageAsset`, `OnlyViaPrefabOverride`,
`OnlyViaSceneOverride`, `OnlyViaLayeredOverride` và `OnlyViaListOverride` phải còn
cùng constructor/`Proof()`; `NotReferenced` phải bị strip. Bốn kiểu override chỉ
có định danh resolve được trong prefab variant, variant nhiều tầng/list hoặc scene instance.
Không suy từ build thành công sang runtime trên thiết bị hay layout Inspector.

Người bảo trì SerNullable chạy test, compile Android/iOS, gesture Inspector,
ảnh batchmode và kiểm gate không Odin trên bản chép riêng:

```text
python -I tools/test_sernullable.py --workdir D:/Temp/sernullable/work/Check --sandbox D:/Unity/Projects/PackageSandbox --utils D:/Unity/Projects/Utils/Core --unity "C:/Program Files/Unity/Hub/Editor/6000.3.19f1/Editor/Unity.exe"
```

Reviewer đọc XML, `receipts.json`, `summary.json`, log và mở từng ảnh trong `shots`
ở crop 1:1. Fixture đặt field thường cạnh override ở indent 0/1/2, label width
khác nhau, panel khoảng 300 pixel vật lý và panel rộng, gồm mixed, scope chỉ đọc
và Play. Ảnh lấy trực tiếp từ Odin PropertyTree và OdinEditor trong batchmode có
đồ họa trên Windows desktop riêng, không chuyển desktop của người dùng. Host ở
tọa độ âm, không gọi `ShowUtility` hoặc `Focus`. Runner dùng viewport 800 point
và ghép các dải RenderTexture ở nguyên độ phân giải để giới hạn chiều cao cửa sổ
Windows không làm mất nội dung; metadata ghi offset pixel của từng dải.
Mọi gesture, ảnh EditMode và Play
chạy chung một `NullableCapture.All`; tối đa ba lượt chụp cho cùng output.
Người bảo trì có thể chạy `--checks-only` trước, rồi dùng cùng lệnh với
`--resume --capture-only` để chụp sau khi test hình học và compile đã pass.
Kiểm pixel cần đối chiếu cả metadata DPI/bounds kèm ảnh. Test gửi click
vào IMGUI, gồm Alt+click mở/đóng foldout con; kết quả compile player không thay
cho chạy trên thiết bị.


Người bảo trì JSON cài package `com.unity.nuget.newtonsoft-json` và chạy assembly
`RiseOn.Serializables.JsonTests` bằng Unity Test Framework ở
PlayMode (`-batchmode -runTests -testPlatform PlayMode`,
`-assemblyNames RiseOn.Serializables.JsonTests`, thêm `-projectPath`,
`-testResults` và `-logFile` trỏ tới sandbox/bằng chứng ngoài repo). Assembly này
chỉ được biên dịch khi có Odin và package Newtonsoft; người kiểm bỏ Newtonsoft
để kiểm nhánh không tích hợp, rồi bỏ Odin thật để kiểm Requirements không cascade.
Người kiểm thêm `com.riseon.serializables` vào `testables` của manifest sandbox
để Unity import các assembly test trong package.
