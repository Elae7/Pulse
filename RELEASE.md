# Pinglo 2.25.0

- **Сбои:** доступные замеры за 30 секунд до и после, точная подсветка проблемного интервала, изменения Wi-Fi, DNS и туннелей рядом со сбоем. Совпадение не доказывает причину.
- **Моя сеть:** автоматическое чтение записей Windows и ограниченный поиск устройств в текущей частной IPv4-подсети только после подтверждения. Без фонового активного поиска.
- **Диагностика:** статус роутера отдельно от теста одного сайта, понятные наблюдения и советы; отчёт и технические данные в подробностях.
- **Помощник:** локальные правила без ИИ. Необязательное уточнение через установленный локальный Ollama, только после отдельного согласия. Pinglo не устанавливает модели и не может проверить дальнейшую маршрутизацию сервера Ollama.
- **Настройки:** компактнее, три прежних раздела и инструменты сохранены.

Перед запуском закрой прошлую версию через значок у часов. Windows 10/11, .NET Framework 4.8. Портативный EXE без цифровой подписи. Проверки сборки, автономные тесты и макеты выполнены на Windows; реальный поиск LAN, запросы к Ollama и проверка Defender не выполнялись.

---

- **Disruptions:** available readings for 30 seconds before and after the event, precise bad-interval highlight, and observed Wi-Fi, DNS and tunnel changes. Correlation is not proof of cause.
- **My Network:** passive Windows records plus a bounded, explicitly confirmed search of the current private IPv4 subnet. No background active discovery.
- **Diagnostics:** router status separate from a one-site internet test, plain-language observations and advice, with reports and technical readings under Details.
- **Helper:** local rules without AI, optional installed local Ollama after explicit consent. Pinglo does not install models or verify the Ollama server's own onward routing.
- **Settings:** compact controls, with the three existing sections and tools preserved.

Quit the previous version from the tray first. Windows 10/11, .NET Framework 4.8. Portable unsigned EXE. Windows build, offline tests and layout checks were run; live LAN discovery, Ollama requests and Defender checks were not performed.
