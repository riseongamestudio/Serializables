# SerType

[← RiseOn.Serializables](../../README.md)

Dev dùng `SerType` để lưu mọi kiểu có tên và `SerType<T>` để lưu kiểu gán được cho
`T`. `T` có thể là class, interface hoặc value type, kể cả generic đã điền tham số.
`Type` trả `System.Type`, hoặc null khi rỗng, thiếu kiểu hay không còn tương thích
với `T`. `IsMissing` phân biệt định danh có dữ liệu nhưng không resolve được với ô
rỗng. Constructor nhận kiểu không tương thích với `T` ném `ArgumentException`.

```csharp
using System;
using System.Collections.Generic;
using RiseOn.Serializables;
using Sirenix.OdinInspector;
using UnityEngine;

public class TypeCatalog : MonoBehaviour {
    [Required, SerializeField] private SerType<IDisposable> resourceType;
    [AllowedReferenceTypes(typeof(object), typeof(IDisposable))]
    [SerializeField] private List<SerType> resourceTypes;

    private void Start() {
        Type selected = resourceType.Type;
        SerType untyped = resourceType;
        Debug.Log(selected);
    }
}
```

## Chọn và kiểm kiểu

Ô value hiển thị tên C# gọn, tooltip ghi namespace, assembly và khả năng tìm script.
Click value để ping, double-click để mở script trùng tên kiểu ngoài cùng (bỏ số
tham số generic), trong cùng assembly. Khi không có duy nhất một script phù hợp,
tooltip giải thích vì sao không ping/mở được. Nút bên phải mở `ChoiceSearchWindow`:
cây theo namespace, dòng ghi tên và assembly; tìm kiếm ghi thêm namespace. Tooltip
của từng dòng là văn bản thuần, tách khỏi thẻ màu của label.

Picker cho phép interface, enum, abstract, internal và kiểu hệ thống của bản build.
Nó không liệt kê các biến thể generic; chính `T` đã điền tham số vẫn được liệt kê.
Giá trị generic do code hoặc drop đưa vào vẫn hiển thị và resolve. Policy
`AllowedReferenceTypes` / `ReferenceTypePolicyAttribute` dùng chung với SerRef,
kể cả policy ở ancestor và trên list. SerType chỉ kiểm assignability và policy,
không yêu cầu kiểu khởi tạo được, có `[Serializable]` hay là managed reference.

Drop object chọn kiểu thực của object. Với `SerType<T>`, GameObject không phù hợp
thì tìm component phù hợp; nhiều kiểu mở cửa sổ chọn. Drop `.cs` tìm trong đúng
assembly do Unity CompilationPipeline xác định, chỉ nhận kiểu ngoài cùng, không
generic, tên bằng tên file. Không có thì từ chối; nhiều namespace cùng tên thì
chọn một. Kiểu chỉ có trong Editor vẫn nhận từ drop/code và hiện cảnh báo bản
build sẽ không tìm ra.

Chọn nhiều object có giá trị khác nhau hiển thị `—`; chọn kiểu hoặc Clear Type
áp dụng cho mọi target trong một Undo. `[Required]` báo khi bất kỳ target nào
không resolve được. Menu chuột phải copy từng phần hoặc chuỗi dùng cho
`Type.GetType`. Equality/hash so định danh, kể cả khi thiếu kiểu; chuỗi null và
chuỗi rỗng tương đương.

## Đổi tên kiểu

Ba phần `localName`, `namespaceName`, `assemblyName` được resolve chính xác, phân
biệt hoa thường. `localName` giữ kiểu lồng và tham số generic với tên assembly
đơn giản, không ghim version. Không tìm assembly khác, dùng alias hoặc sửa dữ liệu
khi deserialize. Cache dùng chung giữ cả kết quả missing, được reset khi vào Play
Mode kể cả khi tắt Domain Reload.

Dev khai tên cũ trên kiểu đích:

```csharp
[SerTypeMigrateFrom("OldResource", "Old.Namespace", "Old.Assembly")]
public class Resource : IDisposable {
    public void Dispose() { }
}
```

Attribute cho phép nhiều khai báo, chỉ phát ra trong Editor; null coi như chuỗi
rỗng, so khớp đúng cả ba phần. Missing có đích phù hợp thì hộp thông báo liệt kê
các đích và nút **Migrate**. Một đích áp dụng ngay, nhiều đích mở cửa sổ chọn;
trùng khai báo trên cùng một kiểu chỉ tính một. Với multi-edit chỉ target có khai
báo khớp được đổi. Không có đích thì chỉ ô value đỏ và tooltip, không có nút.
Migrate hỗ trợ Undo; mở Inspector không sửa dữ liệu.

## IL2CPP và stripping

Khi build, linker processor quét YAML text mọi `.prefab`, `.asset`, `.unity`
được Unity biết trong **Assets và Packages**, kể cả asset ngoài scene, Resources
và Addressables. Prefab variant, nested prefab và scene instance được quét cả
định danh override, kể cả khi chỉ đổi một phần hoặc phần tử list và kế thừa các
phần còn lại qua nhiều tầng prefab. Mỗi định danh resolve được ở bản build được giữ bằng
`preserve="all"`. Với generic, giữ definition và các kiểu tham số; nested type
dùng cú pháp linker. Dev không cần khai danh sách asset nguồn.

**Asset serialize binary không quét được.** Dev lưu asset chứa SerType ở chế độ
text (Editor Settings > Asset Serialization > Force Text). SerType chỉ gán bằng
code lúc chạy cần tự thêm `[UnityEngine.Scripting.Preserve]` hoặc `link.xml` cho
kiểu đó. Bảo toàn metadata generic không tự sinh mọi tổ hợp mã AOT chưa có trong
build; dev kiểm tổ hợp generic sẽ gọi trên thiết bị IL2CPP.

SerType chỉ tra cứu `System.Type` và metadata định danh ở runtime; không quét
assembly, tìm member hay tạo instance bằng reflection. Danh sách kiểu, attribute,
script và YAML được xử lý trong Editor. SerType không có cấu hình Project Settings.
