# Лабораторна №3. TCP-сервер і консольний клієнт

На Windows 11 розпакуй архів. Для швидкої демонстрації запусти Run-Lab3-Demo.cmd з вільним портом 5053. Він відкриває сервер із новою SQLite-базою, запитує розклад і бронює місце 1/1 першого сеансу. Код бронювання виводиться у відповіді JSON. Після демонстрації закрий вікно сервера.

Для ручної перевірки запусти Run-Server.cmd і в іншому PowerShell відкрий папку «Проект»:

    $env:CINEMA_PORT = '5053'
    .\Release\Cinema.Probe.exe LIST_SESSIONS
    .\Release\Cinema.Probe.exe GET_SEATS 1
    .\Release\Cinema.Probe.exe RESERVE 1 1 1 "Олена"
    .\Release\Cinema.Probe.exe GET_ORDER "КОД_ІЗ_ВІДПОВІДІ"
    .\Release\Cinema.Probe.exe BUY "КОД_ІЗ_ВІДПОВІДІ"

За потреби запусти сервер на типовому порту 5050, вказаному у звіті, командою .\Release\Cinema.Server.exe 5050 cinema.db. Для консольного клієнта порт 5050 є типовим. Сценарій демонстрації використовує 5053, щоб окремий сервер не займав порт лабораторної №4.

У папці Release зібрані Windows-програми. Cinema.sln містить вихідний код сервера й консольного клієнта. Для автоматизованої перевірки потрібен Python 3:

    python .\Tests\test_tcp.py .\Release\Cinema.Server.exe
