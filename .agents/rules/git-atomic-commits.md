---
trigger: always_on
description: Zorunlu ayrı ve atomik Conventional Commit kuralı
---

# Git Commit Kuralları (Zorunlu)

- **Ayrı ve Atomik Commit (Zorunlu):** Geliştirmeleri asla tek bir toplu commit olarak atma. Her özellik, modül, varlık (asset), config, hata düzeltmesi ve dokümantasyon değişikliği için **ayrı ve atomik Conventional Commit** oluştur:
  - `feat(<scope>): ...` — yeni özellik / modül / arayüz
  - `fix(<scope>): ...` — hata düzeltmesi
  - `refactor(<scope>): ...` — davranış değiştirmeden kod düzenleme
  - `docs(<scope>): ...` — dokümantasyon, rehber, SQL/gizlilik notları
  - `test(<scope>): ...` — testler
  - `chore(<scope>): ...` / `build(<scope>): ...` — sürüm/config/asset ayarları
- Her geliştirme ayrı bir isimlendirilmiş `feature/...` veya `fix/...` branch'inde yapılır, `--no-ff` ile `main`'e merge edilir ve hem `main` hem feature branch `origin`'e pushlanır.
