# Веб-компоненты SIOnline

Табло и веб-кнопки собираются из [SIOnline](https://github.com/VladimirKhil/SIOnline) и распространяются по [GPL‑3.0](COPYING). Сервер и оконное приложение SImulator находятся в основном дереве форка SI под MIT.

| Компонент | Исходники SIOnline | Патч | Команда сборки | Каталог SImulator |
| --- | --- | --- | --- | --- |
| Веб-кнопки | [c86cd6047af3](https://github.com/VladimirKhil/SIOnline/tree/c86cd6047af33d576487e50c3e1567ea7a24f14b) | [player.patch](player.patch) | `npm run build-lib-player` | `wwwroot2` |
| Табло | [2699c79c80ae](https://github.com/VladimirKhil/SIOnline/tree/2699c79c80ae9496b6bbce0eb8649fdd538d44b6) | [table.patch](table.patch) | `npm run build-lib-table` | `webtable` |

Для каждого компонента откройте отдельную копию указанной версии SIOnline. Примените соответствующий патч командой `git apply <путь-к-патчу>`. Выполните `npm ci --ignore-scripts` и команду сборки из таблицы. Скопируйте `main.js`, `vendor.js`, `vendor.js.LICENSE.txt` и используемые файлы ресурсов из `dist` в соответствующий каталог `src/SImulator/SImulator`. В этом каталоге уже находятся исходники интеграции с SImulator (`index.html`, `script.js` и `style.css`). Их тоже включают в исходники веб-компонентов.

ZIP с соответствующими исходниками, приложенный к релизу, содержит исходные архивы обеих ревизий SIOnline, эти патчи и файлы интеграции.
