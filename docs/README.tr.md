# Bannerlord Yapay Zekâ Düello Sunucusu

[English](../README.md)　·　[简体中文](README.zh-CN.md)　·　[日本語](README.ja.md)　·　[Русский](README.ru.md)　·　**Türkçe**

**Mount & Blade II: Bannerlord** içinde düello yapın, takım savaşlarına katılın veya botlarla antrenman yapın. Mod yalnızca sunucuya kurulur. Oyuncular standart oyun istemcisiyle katılabilir.

| Mod | Nasıl oynanır? |
| --- | --- |
| Düello | `!ft 1`, `!ft 2` veya `!ft 3` ile kazanmak için gereken galibiyet sayısını seçin. Seçimler farklıysa tek raunt oynanır. |
| Takım savaşı | A ve B hazırlık alanlarına geçin. Kadrolar üç saniye değişmezse maç başlar. Takımların eşit sayıda oyuncusu olması gerekmez. |
| Botlarla antrenman | Zorluk heykeline vurun. Tekrar vurarak bot sayısını ona kadar çıkarabilirsiniz. Kolay düzeyde bot ekipmanınızı kopyalar, orta düzeyde becerisi ve canı artar, zor düzeyde silah ve taktikler çeşitlenir. |
| İzleyici | Maçlar arasında izlemek için `!spec`, geri dönmek için `!play` yazın. |

**Yapay zekâ antrenörü.** Kayıt özelliği açılmış bir sürüm, oyuncuların kazandığı uygun rauntlardan dört saldırı yönünün tercih sıklığını öğrenebilir. İncelenmiş geçmiş kayıtlarla yeniden eğitim yapılabilir. **Sunucuda yeni maç kaydı varsayılan olarak kapalıdır.** Tek oyunculu antrenmanlar bilgisayarınıza kaydedilir.

**Sunucu kurulumu.** `MB_SERVER_PATH` değişkenini sunucunun ana klasörüne ayarlayın ve .NET 8 ile derleyin. Oyun içi iletiler varsayılan olarak Çincedir. İngilizce için `ADIMI_MESSAGE_LANGUAGE=en` ayarını kullanın.

```text
dotnet build AdimiDuel_Server/AdimiDuel_Server.csproj -c Release
```

[Sürümler](https://github.com/2142733817a-collab/Bannerlord-AI-Duel-Server/releases) · [Değişiklikler (EN)](../CHANGELOG.md) · [Yapay zekâ antrenörü (EN)](AI-COACH.md) · [Sunucu kılavuzu (ZH)](SERVER-GUIDE.zh-CN.md) · [MIT](../LICENSE)
