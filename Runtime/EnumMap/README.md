# EnumMap

[← RiseOn.Serializables](../../README.md)

`EnumMap<TKey, TValue>`: mỗi giá trị của enum `TKey` một ô `TValue`. Đọc như
`IReadOnlyDictionary`, Unity lưu được. Người gọi có thể kiểm `ContainsKey` hoặc
`TryGetValue` trước khi đọc một số enum chưa biết; số không được khai báo trả `false`.

```csharp
public enum Sfx { Click, Win, Lose }

[SerializeField] private EnumMap<Sfx, AudioClip> clips;

var click = clips[Sfx.Click];
clips[Sfx.Win] = winClip;
foreach (var (sfx, clip) in clips) { /* ... */ }
```

## Dữ liệu lưu

Người bảo trì dữ liệu scene, prefab hoặc asset cần giữ cả số và tên của mỗi key
khi chuyển dữ liệu. Ví dụ dữ liệu của field `clips`:

```yaml
clips:
  entries:
  - key: 0
    name: Click
    value: {fileID: ...}
  - key: 1
    name: Win
    value: {fileID: ...}
```

## Khi enum thay đổi

Unity lưu enum bằng số, nên chèn hay xóa một member ở giữa là số của các member sau nó
lệch đi. EnumMap giữ đúng giá trị nhờ tên lưu kèm mỗi entry. Trước lần đọc đầu tiên,
map khớp các entry với enum hiện tại:

1. Theo **tên**.
2. Theo **tên alias** còn được khai báo cho cùng giá trị.
3. Key nào còn chưa khớp thì theo **số**, để member đổi tên nhưng giữ số vẫn giữ giá trị.

Người sửa enum cần tính các trường hợp sau:

- Entry của member đã xóa bị bỏ qua.
- Member mới chưa có entry thì đọc ra giá trị mặc định. Lần ghi đầu tiên thêm entry cho
  nó.
- Đổi tên và đổi số cùng lúc thì không khớp được.

Việc khớp chỉ diễn ra trong bộ nhớ, trong editor cũng như trong build. Dữ liệu đã lưu giữ
nguyên, trừ khi code ghi vào một member chưa có entry.

## Enum có alias

Người khai báo nhiều tên cùng số nhận một ô chung cho số đó. Tên chuẩn là tên nhỏ
nhất theo `StringComparer.Ordinal`, không phụ thuộc thứ tự khai báo. JSON ghi tên
chuẩn; Inspector sau **Update keys** cũng dùng tên đó, kể cả `[InspectorName]` của
member chuẩn. Dữ liệu lưu bằng tên alias vẫn được nhận diện trước bước khớp số.

Nếu dữ liệu chứa nhiều entry cho cùng một số, entry mang tên chuẩn được ưu tiên;
sau đó là entry đầu tiên có tên alias, rồi entry đầu tiên khớp số. Người sửa enum
cần kiểm lại dữ liệu trước khi xóa đồng thời tên lẫn số của một key.

## Trong Inspector

- Entry lệch với enum hiện tại thì hiện cảnh báo. Bấm **Update keys** để ghi lại
  entry theo enum hiện tại; mỗi target được chọn giữ giá trị của chính nó. Ctrl+Z
  hoàn tác thay đổi trên các Unity object được chọn. Map null dùng ô tạo giá trị của
  Odin; việc xem Inspector không tự tạo map.
- Map là một mục gập mở như mục của trang settings RiseOn, mỗi entry một dòng, nhãn là tên
  đã lưu. Khi mục mở, thanh có ô tìm theo tên. Field gắn `[HideLabel]` thì chỉ hiện các dòng,
  không có thanh. Dòng tô sọc xen kẽ; field gắn `[NoRowShade]` (của `com.riseon.utils`) thì
  không, cho map mà mỗi giá trị là một mục gập mở riêng.
- Attribute Odin gắn trên field map (`[PreviewField]`, `[InlineEditor]`...) áp cho
  từng giá trị.

## Lưu JSON

Dev cài `com.unity.nuget.newtonsoft-json`, rồi đăng ký converter cho từng kiểu map
cụ thể. Dev truyền factory tạo instance mới, khác null và đúng TMap; lớp kế thừa
có thể dùng constructor nhận tham số:

```csharp
using Newtonsoft.Json;
using RiseOn.Serializables;

public sealed class Scores : EnumMap<Sfx, int> {
    public Scores(int initialWin) { this[Sfx.Win] = initialWin; }
}

var settings = new JsonSerializerSettings {
    Converters = {
        new EnumMapJsonConverter<Scores, Sfx, int>(() => new Scores(0)),
        new EnumMapJsonConverter<EnumMap<Sfx, int>, Sfx, int>(() => new EnumMap<Sfx, int>())
    }
};
var json = JsonConvert.SerializeObject(new Scores(7), settings);
var scores = JsonConvert.DeserializeObject<Scores>(json, settings);
```

Dev dùng cùng settings cho đọc và ghi, kể cả map lồng trong dữ liệu khác. Converter
chỉ nhận đúng TMap đã khai, không nhận thay các lớp kế thừa chưa đăng ký. Mỗi giá trị
JSON khác null gọi factory một lần; JSON null trả null. Converter thay entries bằng
dữ liệu JSON, không giữ giá trị mặc định do constructor gán. Dev nâng từ 2.x thêm
đăng ký này để giữ dạng JSON mảng entry giống dữ liệu Unity:

```json
"clips": [
  { "key": 0, "name": "Click", "value": ... },
  { "key": 1, "name": "Win", "value": ... }
]
```

Lúc đọc, converter khớp theo tên rồi theo số như trên, nên file cũ vẫn đọc được sau khi
enum đổi. Nó cũng đọc được dạng `{"Click": ...}` mà Newtonsoft ghi khi chưa có converter.

Không có converter thì Newtonsoft coi EnumMap là dictionary: ghi `{"Click": ...}`, và đọc
lại bị lỗi nếu enum đã xóa hay đổi tên một member có trong file.
