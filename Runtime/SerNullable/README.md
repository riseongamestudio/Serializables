# SerNullable<T>

Dev dùng `SerNullable<T>` cho cấu hình có thể để trống để kế thừa một giá trị khác.
Inspector dùng checkbox để bật override; nhãn và ô giá trị dùng drawer Odin của `T`.

```csharp
[SerializeField, InheritedValue(nameof(DefaultGain), "$GainSource")]
private SerNullable<float> gain;

private float DefaultGain => audioDefaults.Gain;
private string GainSource => audioDefaults.name;

public float Gain => gain.GetValueOrDefault(DefaultGain);
```

Dev tự áp dụng kế thừa ở runtime bằng `GetValueOrDefault(fallback)`. Attribute chỉ
cung cấp preview và giá trị khởi tạo cho Inspector; provider được Odin resolve ở
Editor, không chạy reflection trong player. Member hoặc biểu thức giá trị phải
trả về đúng `T`; nguồn là chuỗi cố định hoặc resolver Odin như `$GainSource`.
Provider được resolve trên từng object khi multi-edit. Lỗi provider hiện tại field.

Dev tạo override bằng `new SerNullable<T>(value)` hoặc chuyển ngầm từ `T`.
`default(SerNullable<T>)` là trống; đọc `Value` khi trống ném
`InvalidOperationException`. Với reference type, một override có thể chứa `null`;
`HasValue` phân biệt rõ với trạng thái kế thừa. Null tường minh được bảo toàn cả
khi Unity dựng lại object inline hoặc đổi null string thành chuỗi rỗng.
Inspector hiển thị `Null` và nút `Create` cho class/list/array null khi override
bật và cho phép sửa. Người sửa bấm `Create` để tạo giá trị rồi sửa bằng drawer gốc;
multi-edit chỉ tạo cho target null, giữ dữ liệu của target đã có giá trị. Một Undo
khôi phục null. Unity object reference và string dùng ô sửa gốc. Người sửa string
bấm chuột phải trong ô để dùng menu Copy/Paste chuẩn của Odin. Copy bị khóa
khi giá trị là null; dùng menu trên nhãn để sao chép cả override null. Paste chuỗi
rỗng tạo override chuỗi rỗng, kể cả khi giá trị trước đó là null và asset đã reload. Một Undo khôi
phục toàn bộ selection. Menu trên nhãn wrapper dùng để copy/paste cả override
và thao tác prefab.

Dev chuyển với nullable struct bằng `SerNullable.FromNullable(value)` và
`optional.ToNullable()`. C# không cho khai `Nullable<T>` trên generic không ràng
buộc; hai helper có `where T : struct` giữ cùng kiểu bọc cho cả struct và class.

Người sửa Inspector thấy giá trị kế thừa mờ và nguồn trong tooltip. Lần bật đầu
sao chép giá trị đang hiệu lực vào dữ liệu Unity. Tắt giữ giá trị override; bật
lại khôi phục giá trị đó, kể cả sau save/reload. Preview không ghi vào object.
Không có provider thì ô mờ ghi `Default`; container giữ cây override để xem và
thêm dòng `Default` mờ bên dưới, tooltip nói rõ nguồn chưa được cung cấp.
Checkbox mixed dùng dấu gạch; khi các
target khác trạng thái override, người sửa thống nhất checkbox trước khi sửa giá
trị. Foldout của preview vẫn mở được. Chế độ Play và scope chỉ đọc khóa cả checkbox.

Dev dùng các kiểu `T` mà Unity serialize được: số, bool, enum, string, Color,
vector, Unity object reference, class/struct serializable, array và `List<T>`.
Giới hạn serialize của Unity vẫn áp dụng cho collection lồng trực tiếp và kiểu
polymorphic inline. Inspector dùng Odin; các thao tác bật/tắt, Undo và prefab
override được Unity serialize. Sửa giá trị dùng vòng ghi, Undo và prefab của
Odin; bật/tắt và Create ghi qua `SerializedProperty`.

[Quay về tổng quan package](../../README.md).
