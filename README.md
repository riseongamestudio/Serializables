# RiseOn.Serializables

Các kiểu bọc để Unity lưu được những thứ nó vốn không lưu được, kèm drawer Odin
cho Inspector: map theo enum, tham chiếu object qua interface, managed reference
có ô chọn type, định danh kiểu, mốc thời gian và cấu hình tùy chọn có kế thừa.

Package `com.riseon.serializables`, namespace `RiseOn.Serializables`.

## Mục lục

- [Yêu cầu](#yêu-cầu)
- [Cài đặt](#cài-đặt)
- [Tổng quan](#tổng-quan)
- [Hướng dẫn nhanh](#hướng-dẫn-nhanh)
- [Thành phần](#thành-phần)
- [Lịch sử thay đổi](#lịch-sử-thay-đổi)
- [Giấy phép](#giấy-phép)

## Yêu cầu

| Phụ thuộc | Version | Cách có | Dùng cho |
|---|---|---|---|
| Unity | 6000.3 | Dev cài qua Unity Hub | Dev chạy Editor và Player |
| [Odin Inspector](https://odininspector.com) | Bản có license | Dev cài từ Asset Store | Dev sửa các kiểu trong Inspector |
| [`com.riseon.utils`](https://github.com/riseongamestudio/Utils/tree/main/Core#readme) | 5.1.1 | Tự cài theo `package.json` | `ForwardAttributesTo`, cửa sổ tìm kiếm, `InlineEditorImitator`, Alt+click foldout đệ quy, mục `[SectionList]` của `ListSerObject` và `ListSerRef`, `[NoRowShade]` của `EnumMap` |
| `com.unity.nuget.newtonsoft-json` | 3.2.2 | Dev tự cài từ Unity Registry, tùy chọn | Biên dịch converter JSON; dev đăng ký converter có kiểu cho `SerRef` và `EnumMap` |

"Tự cài" là Package Manager tự lấy theo version từ Unity Registry và các registry khai
trong manifest, cả khi cài pack bằng git URL. Odin không có trên UPM nên phải cài vào
project trước. Thiếu Odin thì project báo một lỗi từ
`RiseOn.Serializables.Requirements`.

Dev cài package Newtonsoft của Unity để biên dịch các converter (define
`SERIALIZABLES_SUPPORT_NEWTONSOFT` trong assembly của pack). Dev dùng DLL Newtonsoft
trong `Assets/` thì thêm define này vào *Scripting Define Symbols*.
Dev đăng ký `SerRefJsonConverter<TValue>` và `EnumMapJsonConverter<TMap, TKey, TValue>`
trong `JsonSerializerSettings.Converters` cho từng kiểu đóng, dùng cùng settings khi
đọc và ghi. Dev truyền factory có kiểu để tạo từng map, kể cả lớp chỉ có constructor
nhận tham số; xem mục Lưu JSON của [SerRef](Runtime/SerRef/README.md#lưu-json) và
[EnumMap](Runtime/EnumMap/README.md#lưu-json). SerMoment tự dùng converter của pack.
Dev giữ nguyên cấu hình converter khi đã có dữ liệu lưu vì dạng JSON mặc định của
Newtonsoft khác dạng có converter.

## Cài đặt

**Registry RiseOn** (khuyên dùng): thêm registry RiseOn với scope `com.riseon` vào
`Packages/manifest.json`, rồi thêm package:

<!-- riseon:self-install -->
```json
{
  "scopedRegistries": [
    {
      "name": "RiseOn",
      "url": "https://upm.riseongamestudio.com",
      "scopes": ["com.riseon"]
    }
  ],
  "dependencies": {
    "com.riseon.serializables": "3.0.1"
  }
}
```
<!-- /riseon:self-install -->

**Git URL**: phụ thuộc vẫn lấy theo version từ registry: `com.riseon.utils` lấy từ
registry RiseOn như ví dụ trên, hoặc cài bằng git URL trước. Rồi *Package Manager → + →
Add package from git URL*:

```
https://github.com/riseongamestudio/Serializables.git
```

**Thư mục local**: `"com.riseon.serializables": "file:D:/path/to/Serializables"`.

## Tổng quan

| Kiểu | Việc |
|---|---|
| `EnumMap<TKey, TValue>` | Mỗi giá trị của enum một ô: như `Dictionary` nhưng luôn đủ key, lưu được, và vẫn đúng khi enum đổi |
| `SerObject<T>`, `ListSerObject<T>` | Tham chiếu tới `UnityEngine.Object` qua interface `T`, asset hay object trong scene |
| `SerRef<T>`, `ListSerRef<T>` | `[SerializeReference]` với ô chọn type riêng cho từng phần tử |
| `SerType`, `SerType<T>` | Định danh `System.Type`, giữ nguyên dữ liệu khi đổi tên hoặc thiếu assembly |
| `SerMoment` | Thời điểm lưu bằng mili giây Unix, dùng như `DateTime` ở UTC+0 |
| `SerNullable<T>` | Override tùy chọn; để trống để kế thừa, với preview nguồn trong Inspector |

Attribute Odin gắn trên field kiểu bọc (`[InlineEditor]`, `[Required]`,
`[PreviewField]`) có tác dụng lên giá trị bên trong, nhờ `ForwardAttributesTo` của
`com.riseon.utils`.

Dev lưu kiểu bằng `SerType` hoặc `SerType<T>`; xem [chọn kiểu, migration và IL2CPP](Runtime/SerType/README.md).

Dev giới hạn type cho field managed reference bằng `[AllowedReferenceTypes]`; xem
[cách khai policy và mở rộng cho cây](Runtime/SerRef/README.md#giới-hạn-type-trong-inspector).

Dev khai cấu hình kế thừa bằng `SerNullable<T>` và `[InheritedValue]`; xem
[API và thao tác Inspector](Runtime/SerNullable/README.md).

## Hướng dẫn nhanh

```csharp
using RiseOn.Serializables;
using UnityEngine;

public enum Sfx { Click, Win, Lose }
public interface IDamageable { void Hit(int amount); }
public interface IReward { void Give(); }

public class Example : MonoBehaviour {
    [SerializeField] private EnumMap<Sfx, AudioClip> clips;   // đủ ô Click, Win, Lose
    [SerializeField] private SerObject<IDamageable> target;   // kéo vào object nào cài IDamageable
    [SerializeField] private ListSerRef<IReward> rewards;     // mỗi phần tử chọn một lớp cài IReward
    [SerializeField] private SerType<IDamageable> damageableType; // chọn kiểu cài IDamageable
    [SerializeField] private SerMoment createdAt;             // lưu dạng mili giây Unix

    private void Start() {
        var click = clips[Sfx.Click];
        target.Value?.Hit(10);
        foreach (var reward in rewards) reward.Give();
        Debug.Log(createdAt);
    }
}
```

## Thành phần

| Thành phần | Việc | Chi tiết |
|---|---|---|
| `EnumMap` | Map theo enum | [Runtime/EnumMap](Runtime/EnumMap/README.md) |
| `SerObject`, `ListSerObject` | Tham chiếu object qua interface | [Runtime/SerObject](Runtime/SerObject/README.md) |
| `SerRef`, `ListSerRef` | Managed reference có ô chọn type | [Runtime/SerRef](Runtime/SerRef/README.md) |
| `SerType`, `SerType<T>` | Chọn kiểu, migrate chủ động và bảo toàn kiểu trong IL2CPP | [Runtime/SerType](Runtime/SerType/README.md) |
| `SerMoment` | Thời điểm, dùng như `DateTime` | [Runtime/SerMoment](Runtime/SerMoment/README.md) |
| `SerNullable<T>` | Override tùy chọn có nguồn kế thừa | [Runtime/SerNullable](Runtime/SerNullable/README.md) |

Drawer cho Inspector nằm trong `Editor/`, cùng tên thư mục với thành phần.

## Lịch sử thay đổi

Xem [CHANGELOG.md](CHANGELOG.md).

## Giấy phép

MIT, xem [LICENSE.md](LICENSE.md).