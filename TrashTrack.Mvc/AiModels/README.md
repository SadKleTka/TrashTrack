# AiModels

Сюда кладётся обученная модель `bins.onnx` (путь задаётся в `appsettings.json` → `Ai:ModelPath`).

1. Откройте `Training/train_bins_colab.ipynb` в Google Colab и запустите все ячейки.
2. Скачанный `bins.onnx` положите в эту папку.
3. Последняя ячейка ноутбука печатает классы модели. Опишите каждый в `appsettings.json` → `Ai:Classes`:
   - бак: `{ "Kind": "Bin", "FillLevel": 0..100 }`;
   - мусор вне бака: `{ "Kind": "Garbage", "WasteType": "Household" | "Bulky" | "Construction" | "Green" }`.
4. Перезапустите сайт и проверьте `GET /api/Analysis/status`: у всех классов должно быть `configured: true`.

Переобучать на другом компьютере не нужно: файл просто копируется вместе с проектом.
