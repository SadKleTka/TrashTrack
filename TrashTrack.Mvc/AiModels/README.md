# AiModels

Сюда кладётся обученная модель `bins.onnx` (путь задаётся в `appsettings.json` → `Ai:ModelPath`).

1. Откройте `Training/train_bins_colab.ipynb` в Google Colab и запустите все ячейки.
2. Скачанный `bins.onnx` положите в эту папку.
3. Последняя ячейка ноутбука печатает классы модели. Опишите каждый в `appsettings.json` → `Ai:Classes`:
   - бак: `{ "Kind": "Bin", "FillLevel": 0..100 }`;
   - мусор вне бака: `{ "Kind": "Garbage", "WasteType": "Household" | "Bulky" | "Construction" | "Green" }`.
4. Перезапустите сайт и проверьте `GET /api/Analysis/status`: у всех классов должно быть `configured: true`.

Переобучать на другом компьютере не нужно: файл просто копируется вместе с проектом.

## Текущая модель

`bins.onnx` — YOLO11n, обучена 14.12.2026 на датасете [Garbage Bin Level](https://universe.roboflow.com/tehnik220/garbage-bin-level/dataset/1) (автор tehnik220, лицензия CC BY 4.0).

- Классы: `empty`, `full`, `half`, `high`, `low`, `overfull` (уровни заполненности — в `appsettings.json` → `Ai:Classes`).
- Вход `[1, 3, 640, 640]`, выход `[1, 10, 8400]`.
- mAP50 на валидации: 0.79 (всего 8 фото в валидации — цифра приблизительная). `high` и `low` распознаются хуже остальных.
- Классов «мусор рядом с баком» в этом датасете нет, поэтому `hasGarbageNearby` пока всегда `false`.
