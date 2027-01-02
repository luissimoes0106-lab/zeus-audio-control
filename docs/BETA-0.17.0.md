# ZEUS Beta 0.17.0 — Mouse brabo: delay, spin-out e bateria real

ZEUS de áudio/mic/perfis/rota/conta/tema intacto. Sem cheat/macro/injeção.

## Bateria real Delux M900 Pro
Receiver 2.4G `1d57:fa60`, coleção vendor UsagePage 0x000A, input report 3
a cada ~2 s: `03 3d 40 <estado> <percent>` (3d=M900PRO, 40=power,
estado 2=cheio, 3=carregando com nível congelado — desliga/liga na chave
pra remediar). Leitura passiva, nada enviado ao mouse. Protocolo público:
omarchy-delux-m900 (docs/re/findings.md). Aviso ≤15%.

## Delay: causas e ordem de teste
Receiver longe/USB 3.0 (ruído 2.4 GHz) → extensor 15–30 cm do pad;
polling 4K/8K pesando CPU → testa 1000 Hz; motion sync ~0,5 ms a 1000 Hz
(desliga ou sobe polling); ripple/smoothing + DPI alto → 400/800/1600;
angle snapping/aceleração driver OFF; debounce 4 ms; bateria baixa/sleep;
Windows aceleração OFF, 6/11, energia alto desempenho, USB selective
suspend OFF; teste cabo 5 min separa rádio de sensor.

## Spin-out (olhar pro céu)
PAW3395 650 IPS/50G é quase impossível estourar na mão. Causa real:
cabelo/lint na lente, LOD 1 mm em pad macio/skate grosso (testa 2 mm),
superfície brilhante/estampada, skate descolado, receiver/bateria/polling.
Se continua limpo, cabo, pad fosco, 1000 Hz: sensor/firmware, garantia.

## Config recomendada M900 Pro
800 DPI · 1000 Hz (2000 testando FPS) · LOD 1 mm (2 mm anti-spinout) ·
debounce 4 ms · motion sync OFF@1K/ON@2K+ · ripple OFF · angle OFF ·
aceleração OFF · sensor HP · sleep 10+ min · receiver perto.
Bateria 400 mAh: ~65 h @1K, ~30 h @2K/4K/8K. Click latency ~6 ms
(TechPowerUp), motion ~0,5 ms atrás referência @1K sem motion sync.
