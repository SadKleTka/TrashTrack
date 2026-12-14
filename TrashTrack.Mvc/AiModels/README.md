# AiModels

Сюда кладётся обученная модель `bins.onnx` (путь задаётся в `appsettings.json` → `Ai:ModelPath`).

## Как дообучить

1. Откройте `Training/train_bins_colab.ipynb` в Google Colab (T4 GPU, секрет `ROBOFLOW_API_KEY`) и запустите все ячейки.
   Ноутбук сам собирает 5–7 тысяч фото: старый датасет Roboflow, ещё 7 датасетов Roboflow, 3000 фото из
   [Garbage Bin Status (GBS)](https://zenodo.org/records/14711706) (CC BY 4.0) и 600 фоновых фото без баков из COCO.
   Обучение сохраняется на Google Drive: если Colab оборвался, запустите все ячейки снова — продолжится с последней эпохи.
2. Скачанный `bins.onnx` положите в эту папку.
3. Классы итоговой модели: `empty, low, half, high, full, overfull, bin, urn, garbage` — все уже описаны в `Ai:Classes`.
   Если меняете набор классов, опишите каждый:
   - бак: `{ "Kind": "Bin", "FillLevel": 0..100 }`;
   - урна (выносят руками, мусоровоз не нужен): `{ "Kind": "Urn" }`;
   - мусор вне бака: `{ "Kind": "Garbage", "WasteType": "Household" | "Bulky" | "Construction" | "Green" }`;
   - `MinConfidence` — свой порог уверенности для класса (у `overfull` 0.55 против ложных тревог).
4. Перезапустите сайт и проверьте `GET /api/Analysis/status`: у всех классов должно быть `configured: true`.

Переобучать на другом компьютере не нужно: файл просто копируется вместе с проектом.

## Текущая модель

`bins.onnx` — YOLO11n, обучена 14.12.2026 на датасете [Garbage Bin Level](https://universe.roboflow.com/tehnik220/garbage-bin-level/dataset/1) (автор tehnik220, лицензия CC BY 4.0), ~300 фото.

- Классы: `empty`, `full`, `half`, `high`, `low`, `overfull`.
- Вход `[1, 3, 640, 640]`, выход `[1, 10, 8400]`.
- mAP50 на валидации: 0.79 (всего 8 фото в валидации — цифра приблизительная).
- Классов `urn` и `garbage` в ней нет: урны она не отличает от контейнеров. Это исправит дообучение по ноутбуку выше.
