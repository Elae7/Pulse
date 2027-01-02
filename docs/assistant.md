# Помощник / Helper

В разделе «Диагностика» раскрой «Помощник». Совет Pinglo формируется правилами на основании текущих замеров, без ИИ, интернета или учётной записи.

Кнопка «Уточнить с ИИ» необязательна. Перед каждым запросом пользователь подтверждает, что уже отключил облачные функции в Ollama (локальный режим), и разрешает отправку замеров. После подтверждения Pinglo обращается только к локальному Ollama по адресу `127.0.0.1:11434`, проверяет список уже установленных моделей, исключает удалённые/облачные модели и выбирает небольшую GGUF-модель. Если подходящей модели нет или она недоступна, обычный совет остаётся. Pinglo ничего не устанавливает, не загружает модели, не запускает команды и не меняет параметры сети. В запросе только числа измерений и фиксированные статусы, без имён, адресов, названий приложений и содержимого пакетов. ИИ может ошибаться: ответ — подсказка, а не доказанная причина сбоя. Запрос ограничен двадцатью секундами и отменяется при сворачивании помощника, уходе из диагностики, скрытии или сворачивании окна. Pinglo обращается только к 127.0.0.1, но не может проверить дальнейшую маршрутизацию самим сервером Ollama; при сомнениях оставь обычный совет по правилам.

В настройках сразу видны тема, виджет/уведомления и пауза. Язык, стиль, анимация и остальные существующие инструменты находятся в «Дополнительные настройки». Параметры и их значения не меняются.

## English

Open **Diagnostics → Helper** for immediate rule-based advice, without AI, internet access or an account.

**Ask AI** is optional. Before each request the user confirms that cloud features in Ollama have already been disabled (local-only mode) and allows this request. After confirmation Pinglo contacts only Ollama on this PC at `127.0.0.1:11434`, checks installed models and rejects remote/cloud models before selecting a small GGUF model. No installation, model download, shell action or network-setting change is performed. Requests contain measurement numbers and fixed status codes only, not names, addresses, app names or packet payloads. AI can be wrong: its answer is a suggestion, not a diagnosis. Requests time out after twenty seconds and are cancelled when collapsing the helper, leaving Diagnostics, hiding or minimizing the window. Pinglo contacts 127.0.0.1 only but cannot verify the Ollama server’s own onward routing; if uncertain, keep using the rule-based advice.

Settings show the everyday theme, widget/notifications, and pause controls first. Language, style, motion and existing secondary tools remain under **More settings**, with no changes to defaults.

References: https://docs.ollama.com/api/tags · https://docs.ollama.com/api/generate · https://docs.ollama.com/faq
