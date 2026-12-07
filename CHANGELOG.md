# Lịch sử thay đổi

Mọi thay đổi đáng kể của `com.riseon.serializables` được ghi ở đây. Định dạng theo
[Keep a Changelog](https://keepachangelog.com/vi/1.1.0/), đánh số theo
[Semantic Versioning](https://semver.org/lang/vi/).

## [Unreleased]

## [3.0.1] - 2026-12-07

### Thay đổi

- Người kiểm chạy hai ca migration drawer trong EditorWindow ngoài màn hình, chờ layout ổn định và bấm tâm rect nút Migrate thực; giữ kiểm multi-selection, Undo/Redo và tải lại từ đĩa trong suite tổng.

- Dev đọc mục 3.0.0 như lịch sử bản đã phát hành để áp dụng hướng dẫn cấu hình converter JSON.

## [3.0.0] - 2026-12-07

### Thay đổi

- Dev dùng Newtonsoft đăng ký `SerRefJsonConverter<TValue>` và
  `EnumMapJsonConverter<TMap, TKey, TValue>` trong `JsonSerializerSettings.Converters`
  cho cả đọc và ghi; converter không còn tự gắn vào SerRef/EnumMap khi cài Newtonsoft.
  Dev truyền factory `() => new MyMap(...)` cho từng kiểu map cụ thể; factory phải
  trả instance mới, khác null, đúng kiểu TMap. Lớp kế thừa không cần constructor rỗng.
- Dev nâng từ 2.x giữ cùng converter settings ở mọi nơi lưu/đọc JSON để giữ dạng
  giá trị trần của SerRef và mảng entry của EnumMap; xem ví dụ ở README từng kiểu.
  Dữ liệu Unity và dạng JSON có converter giữ nguyên. SerMoment vẫn tự gắn converter.
- Người bảo trì chạy bộ JsonTests khi có package Newtonsoft để kiểm round-trip,
  alias/số enum, null, factory và dữ liệu lỗi; nhánh tạo SerRef/map dùng constructor
  có kiểu thay cho Activator hoặc tìm constructor lúc chạy.

- Dev cài dependency tối thiểu đã kiểm cùng pack: `com.riseon.utils` 5.1.1.

## [2.3.1] - 2026-12-05

### Sửa

- Người bảo trì drawer và linker dùng `nameof` để compiler kiểm tên member;
  serialized key và dữ liệu hiện có giữ nguyên. Helper migration và chọn type
  nằm trong luồng vẽ Inspector; test kích nút và lựa chọn migration của drawer.
- Người bảo trì test và fixture dùng PascalCase cho hằng cục bộ.

### Nâng cấp

- Dev dùng Utils từ **4.2.0** theo dependency mới; API Serializables không đổi,
  không cần chuyển dữ liệu asset.

## [2.3.0] - 2026-12-05

### Thêm

- Dev dùng `SerNullable<T>` để serialize override tùy chọn cho struct, reference
  type và collection Unity hỗ trợ; API phân biệt trống với override null, hỗ trợ
  fallback, equality và chuyển với nullable struct qua helper có ràng buộc kiểu.
- Người sửa Inspector dùng checkbox, preview kế thừa cùng tooltip nguồn từ
  `[InheritedValue]`; lần bật đầu sao chép nguồn, bật lại giữ override cũ. Drawer
  hỗ trợ foldout, list, lồng tầng, HideLabel, multi-edit, Undo và prefab revert.
  Play và scope chỉ đọc khóa cả checkbox; provider lỗi được báo tại field.

### Sửa lỗi

- Odin đọc/ghi giá trị ngữ nghĩa của mọi `SerNullable<T>` qua cùng một accessor;
  menu string dùng Copy/Paste chuẩn của Odin. Copy string null bị khóa, menu
  trên nhãn sao chép được cả override null. Repaint giữ nguyên null tường minh.
- Người sửa Inspector Paste vào string override null nhận đúng giá trị ở runtime;
  gồm chuỗi rỗng sau asset reload ở chọn đơn/multi-edit. Một Undo/Redo giữ đồng
  bộ giá trị và trạng thái null của toàn bộ selection.
- Người sửa Inspector tạo class/list/array từ override null bằng `Create`, gồm
  lựa chọn nhiều object có cả null và giá trị; Undo khôi phục trạng thái null.

### Nâng cấp

- Dev nâng lên 2.3.0 để dùng API bổ sung; field key và GUID hiện có giữ nguyên.

## [2.2.0] - 2026-12-04

### Thêm

- `SerType` và `SerType<T>` lưu định danh kiểu chính xác, cache cả kết quả missing,
  giữ nguyên dữ liệu khi refactor và hỗ trợ generic, equality cùng chuyển sang SerType.
- Inspector có ô value gọn, picker theo namespace, tooltip riêng, ping/mở script,
  drop object hoặc `.cs`, `[Required]`, multi-edit và Undo. Kiểu Editor có cảnh báo
  khi bản build không thể resolve; policy lọc kiểu dùng chung với SerRef.
- `[SerTypeMigrateFrom]` cung cấp migration chủ động từ tên cũ, chọn đích khi có
  nhiều khai báo phù hợp và giữ các target không khớp trong multi-edit.
- Build IL2CPP giữ kiểu chỉ được tham chiếu qua SerType trong asset YAML thuộc
  Assets/Packages bằng linker processor. Asset binary và kiểu chỉ gán bằng code
  cần dev tự bảo toàn theo hướng dẫn SerType.

### Sửa

- Bảo toàn kiểu SerType được đổi trên prefab variant, nested prefab và scene
  instance, gồm giá trị kế thừa qua nhiều tầng và phần tử list.

### Nâng cấp

- Thay đổi bổ sung dùng minor **2.2.0**; không đổi field key hay GUID hiện có.
  Phát hành Utils **4.1.0** có tooltip dòng trước, rồi cập nhật version
  và documentationUrl của Serializables cùng lúc phát hành. Dependency tối thiểu
  Utils là 4.1.0; khi phát triển dùng cả hai source package local.


## [2.1.0] - 2026-12-04

### Thêm

- Dev dùng `[AllowedReferenceTypes]` để giới hạn picker managed reference trực tiếp,
  `SerRef<T>` và từng item `ListSerRef<T>` theo concrete type hoặc marker/interface.
  Policy theo ancestor của property, hỗ trợ nhiều tầng và policy riêng cho từng field.
- Tác giả pack cây kế thừa `ReferenceTypePolicyAttribute` để khai contract và phép
  kiểm type; phần Editor nối vào TypeFilter của Odin và giữ ràng buộc serialize,
  declared type cùng filter có sẵn. Implementation Editor là internal.
- Người sửa Inspector thấy lỗi tại path của giá trị cũ sai policy; dữ liệu vẫn được
  giữ. Field có policy dùng menu **Clear Reference** để xóa chủ động và ẩn các
  đường thay type không lọc; trình dựng generic không chạy trên field có policy.

### Sửa

- Dev chọn được concrete type chỉ có constructor nhận tham số qua policy picker
  trực tiếp và wrapper; provider không tự bắt buộc constructor rỗng. Dev có thể
  giữ cấu hình tạo instance bằng `PolymorphicDrawerSettings` của field.
- Người dùng chọn type trên field có policy qua `ChoiceSearchWindow` của Utils;
  bridge giữ tập type đã lọc, Undo/Redo và dữ liệu cũ khi chỉ mở cửa sổ.

### Nâng cấp

- Người nâng project cài Utils **4.0.2** trở lên theo dependency mới. Dev giữ nguyên
  field key, GUID, dữ liệu và các caller hiện có của Serializables; chỉ gắn policy
  cho field cần giới hạn và kiểm dữ liệu cũ được Inspector báo lỗi.
- Người phát hành dùng minor **2.1.0** cho API bổ sung; version và documentationUrl
  của manifest giữ ở bản đã phát hành tới bước release.

## [2.0.2] - 2026-12-03

### Sửa

- Người bảo trì dùng tên hằng cục bộ `Styles` đúng quy ước PascalCase trong
  `SerMoment.TryParse`; người dùng giữ nguyên API, dữ liệu serialize và cách parse.

## [2.0.1] - 2026-12-03

### Sửa

- Người bảo trì Ads dùng `nameof` cho field nội bộ của EnumMap từ assembly
  `RiseOn.Ads.Editor`; quyền friend giữ nguyên public API và dữ liệu serialize.

## [2.0.0] - 2026-12-03

### Sửa

- Người bảo trì dùng cùng revision tooling cho launcher, lint và release; validator kiểm meta/GUID ở gốc plugin `.androidlib`.

### Đồng bộ chung

- Người bảo trì dùng launcher, checklist và workflow lint/release cùng revision UPM có kiểm SHA/digest. Dev chạy `python tools/riseon.py check` theo CONTRIBUTING; repo nguồn giữ tooling ngoài archive package.

- Người dùng tra repository nguồn từ metadata package và cài đúng version của manifest trong ví dụ README. Người bảo trì kiểm bytes C# trong worktree, Git blob và archive trước khi phát hành; version giữ nguyên tới bước phát hành.

### Sửa

- Người chọn nhiều Unity object có thể bấm **Update keys** mà mỗi EnumMap giữ giá
  trị riêng; một lần Ctrl+Z hoàn tác cả thao tác. Field map null để Odin cung cấp
  thao tác tạo giá trị, không gây lỗi khi mở Inspector.
- `ContainsKey` trả `false` cho số enum chưa khai báo, thống nhất với `TryGetValue`.
- EnumMap nhận enum có alias: mỗi số một ô, tên chuẩn nhỏ nhất theo thứ tự ordinal;
  dữ liệu Unity và JSON nhận mọi tên alias. Khi nhiều entry cùng số, tên chuẩn
  được ưu tiên, rồi tên alias theo thứ tự lưu, cuối cùng mới khớp số.
- `SerObject<T>.Value` trả `null` cho Unity object đã hủy, thống nhất với `IsNull`.
  Drawer sửa được cả plain Odin tree; tree có Unity serialization root giữ Undo.
- Callback của `ListSerObject` dùng `nameof`, được kiểm cả khi compile player.

### Đổi

- Hai resolver Odin `ListSerObjectResolver<T>` và `ListSerRefResolver<T>` là
  implementation internal; Odin vẫn tự đăng ký chúng theo priority của pack.
- Dependency tối thiểu `com.riseon.utils` là **3.0.0**; project phát triển dùng
  source Utils local cho đến khi dependency này được phát hành.
- README con tập trung vào tích hợp và dữ liệu lưu; người dùng xem khai báo/XML
  trong code khi cần danh sách member.

### Nâng cấp

- Người viết Editor tool bỏ tham chiếu trực tiếp tới `ListSerObjectResolver<T>`
  và `ListSerRefResolver<T>`; để Odin chọn resolver cho field `ListSerObject<T>`
  hoặc `ListSerRef<T>`. Tool cần resolver riêng kế thừa base resolver của Odin.
- Bản phát hành tiếp theo của Serializables cần **major 2.0.0** để thể hiện contract
  đã bỏ `[FlattenSingleKey]` và drawer nhận drop trên `SerObject<T>[]` hoặc
  `List<SerObject<T>>` trong dòng 1.0.x. Xóa `[FlattenSingleKey]` khỏi field; dùng
  `ListSerObject<T>` khi cần picker/drop của pack. Không đổi tag đã phát hành.
- Người nâng project cài Utils 3.0.0 cùng Serializables; sửa caller của Utils theo
  CHANGELOG của Utils. Version và documentationUrl của manifest chờ bước phát hành.
- Người có enum alias kiểm giá trị và bấm **Update keys** để lưu một entry chuẩn
  cho mỗi số. Bước này không đổi field key hoặc GUID và không tự sửa dữ liệu project.

## [1.0.6] - 2026-11-26

### Thêm

- `EnumMap` theo `[NoRowShade]` của `com.riseon.utils`: field gắn nó thì các dòng không tô
  sọc xen kẽ.

### Sửa

- Ô search trên thanh của `EnumMap` nằm giữa thanh theo chiều dọc; trước đó nó dính
  mép trên vì kiểu ô search thấp hơn một dòng.

### Đổi

- Phụ thuộc RiseOn lên bản phát hành cùng đợt: `com.riseon.utils` 2.0.0.

## [1.0.5] - 2026-11-20

### Đổi

- Cần Unity 6000.3, bản đang dùng để phát triển: `package.json` ghi `unity`, nên Package
  Manager không cài pack vào project Unity cũ hơn.
- Phụ thuộc RiseOn lên bản phát hành cùng đợt: `com.riseon.utils` 1.0.18.

## [1.0.4] - 2026-11-20

### Thêm

- Kéo object từ Project hay Hierarchy vào `ListSerObject`: thả ở tay nắm, ở ×, ở khe giữa hai
  dòng hay dưới dòng cuối thì chèn vào đúng chỗ đó, các dòng dạt ra mở một ô cho nó; thả lên ô
  object của một dòng thì ô đó nhận; thả lên thanh tiêu đề thì thêm vào cuối, cả mục sáng lên.
- + của `ListSerObject` mở cửa sổ tìm kiếm của ô `SerObject` và thêm object được chọn vào cuối;
  chọn None thì thêm một dòng trống.

### Đổi

- `EnumMap` là một mục gập mở như mục của trang settings RiseOn: tên trên thanh, ô tìm trên
  thanh khi mục mở, các key là dòng sọc của `SectionRows`. Gắn `HideLabel` thì chỉ vẽ các dòng,
  không thanh và khung: nơi chứa map đã đặt tên và khung cho nó. Nút cập nhật key thành
  **Update keys**, nằm trong hộp cảnh báo.
- `ListSerRef`, `ListSerObject` vẽ thành mục `[SectionList]`: + trên thanh, × ở dòng, kéo tay
  nắm đổi chỗ. Cần `com.riseon.utils` 1.0.15.
- `EnumMap` bỏ Alt+Shift+click riêng của nó: Alt+click foldout của map mở hay gập mọi thứ
  bên dưới nhờ `RecursiveFoldoutDrawer` của `com.riseon.utils`, như mọi foldout khác.

### Bỏ

- `[FlattenSingleKey]`: map của enum một member vẽ như mọi map khác. Xóa attribute khỏi field
  đang gắn nó.
- Drawer nhận object kéo vào mảng `SerObject<T>[]` và `List<SerObject<T>>`: hai kiểu đó là list
  của Odin như mọi list khác. Muốn kéo object vào thì đổi field sang `ListSerObject<T>`.

## [1.0.3] - 2026-09-28

### Đổi

- Symbol bật converter JSON đổi từ `HAS_NEWTONSOFT` thành `SERIALIZABLES_SUPPORT_NEWTONSOFT`,
  mang tiền tố tên pack để không trùng với symbol project tự đặt. Project dùng package
  Newtonsoft không phải sửa gì. Project dùng DLL Newtonsoft và đã tự thêm `HAS_NEWTONSOFT` vào
  *Scripting Define Symbols* thì đổi sang tên mới, nếu không các converter JSON sẽ không được
  biên dịch.

## [1.0.2] - 2026-09-25

### Sửa

- Pack tự dùng Odin nên có assembly `RiseOn.Serializables.Requirements` của riêng nó: thiếu Odin Inspector,
  hoặc thiếu define `ODIN_INSPECTOR` ở nền tảng đang chọn, thì báo một lỗi nói rõ pack này cần Odin.

## [1.0.1] - 2026-09-25

### Sửa

- Các assembly dùng Odin có thêm `defineConstraints: ODIN_INSPECTOR`: thiếu Odin thì chúng
  được bỏ qua, và lỗi giải thích nằm ở `RiseOn.Utils.Requirements`.
- Phụ thuộc tối thiểu `com.riseon.utils` 1.0.1.

## [1.0.0] - 2026-09-23

### Thêm

- `EnumMap<TKey, TValue>`: map theo enum, luôn đủ key, lưu được. Mỗi entry lưu cả số lẫn
  tên của key, nên giá trị vẫn đúng khi enum chèn, xóa hay đổi tên member.
  `[FlattenSingleKey]` vẽ map của enum chỉ có một member thành một ô giá trị.
- `SerObject<T>`, `ListSerObject<T>`: tham chiếu `UnityEngine.Object` qua interface. Nút chọn
  mở cửa sổ tìm kiếm của `com.riseon.utils`, tô sẵn giá trị đang gán.
- `SerRef<T>`, `ListSerRef<T>`: `[SerializeReference]` có ô chọn type cho từng phần tử.
- `SerMoment`: thời điểm lưu bằng mili giây Unix, dùng như `DateTime` ở UTC+0: cộng
  trừ, so sánh, định dạng, đọc từ chuỗi, đổi qua lại với `DateTime` và `DateTimeOffset`.
  Drawer gập mở: dòng tiêu đề theo UTC+0 bôi đen copy được, mở ra là slider cho giờ,
  phút, giây, mili giây, ngày, tháng, năm; chuột phải có Now và Reset.
  Giờ mạng nằm ở `NetworkTime` của `com.riseon.utils.network`.
- `SerMoment`, `SerRef<T>`, `SerObject<T>` gắn `[DataContract]`: Newtonsoft.Json ghi và đọc được mà
  pack không phụ thuộc Newtonsoft.
- Converter JSON cho `SerRef<T>` (bỏ tầng `value`), `SerMoment` (số mili giây trơn) và
  `EnumMap<TKey, TValue>` (mảng entry, đọc được sau khi enum đổi), tự bật khi project có
  `com.unity.nuget.newtonsoft-json`.
- Drawer Odin cho các kiểu trên.