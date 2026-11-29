# Status etapów ModernFormsNext 2.0.0

Ostatni zamknięty etap to S01. **S02-a jest zintegrowany** i spełnia
bramę `baseline-perf` dla Windows software 3.x. **S02-b jest zintegrowany**
jako ad10f5a. **S02-c jest zintegrowany** jako `e366302` przez
PR #560. **S02-d was integrated** as `e2f3040` through PR #562.
Rendering remains on the UI thread with the existing schedule. The cap
remains experimental, and the evidence for `pacing-contract` is partial.
**S02-e** presents hardware prototypes and a recommendation for the owner.
[S02-d report](MODERNFORMSNEXT-2.0.0-S02-D-REPORT.md) ·
[S02-e report](MODERNFORMSNEXT-2.0.0-S02-E-REPORT.md)
Bramę software-4x właściciel zaakceptował warunkowo dla
`develop/2.0.0`. Koszt pierwszego użycia glifów w Windows podlega
ponownej ocenie przed publikacją w [#561](https://github.com/ProGraMajster/ModernFormsNext/issues/561).
Android pozostaje Experimental. Wynik fizycznego ARM64 dotyczy stron
4 KiB. Wcześniejszy wzrost CPU podczas przewijania i p99 nie powtórzył
się w tej skali. Zgłoszenia #114, #58, #64,
#337 i #419 pozostają otwarte.
[Raport S02-c](MODERNFORMSNEXT-2.0.0-S02-C-REPORT.md) ·
[PR #560](https://github.com/ProGraMajster/ModernFormsNext/pull/560)
[Program pomiarów](PERFORMANCE-BENCHMARKS.md)
[Raport S02-a](MODERNFORMSNEXT-2.0.0-S02-A-REPORT.md) · [PR S02-a](https://github.com/ProGraMajster/ModernFormsNext/pull/557) · [Raport S02-b](MODERNFORMSNEXT-2.0.0-S02-B-REPORT.md)
[Plan główny](MASTER-PLAN.md) · [Dane planu](implementation-plan.json)

| Etap | Stan | Issue ukończone / wszystkie |
| --- | --- | ---: |
| [S01](#s01) | ukończony | 2 / 2 |
| [S02](#s02) | in progress, S02-e in review | 0 / 9 |
| [S03](#s03) | proponowany | 0 / 20 |
| [S04](#s04) | proponowany | 0 / 20 |
| [S05](#s05) | proponowany | 0 / 29 |
| [S06](#s06) | proponowany | 0 / 21 |
| [S07](#s07) | proponowany | 0 / 13 |
| [S08](#s08) | proponowany | 0 / 5 |
| [S09](#s09) | proponowany | 0 / 2 |

## S01

Zgodność .NET i selektywna walidacja.

| Zadanie | Issue | Priorytet | Stan audytu | GitHub Project | Target version |
| --- | --- | --- | --- | --- | --- |
| S01-a | [#436](ISSUES-AUDIT.md#issue-436) | P0 | ukończone | Done | — |
| S01-b | [#435](ISSUES-AUDIT.md#issue-435) | P0 | ukończone | Done | 2.0.0 |

## S02

Bazowe pomiary, migracja software i akceleracja GPU.

| Zadanie | Issue | Priorytet | Stan audytu | GitHub Project | Target version |
| --- | --- | --- | --- | --- | --- |
| S02-a | [#114](ISSUES-AUDIT.md#issue-114) | P0 | plan · partial | Backlog | 2.0.0 |
| S02-a | [#58](ISSUES-AUDIT.md#issue-58) | P0 | plan · partial | Backlog | 2.0.0 |
| S02-b | [#64](ISSUES-AUDIT.md#issue-64) | P0 | plan · partial | Backlog | 2.0.0 |
| S02-c | [#337](ISSUES-AUDIT.md#issue-337) | P1 | plan · partial | Backlog | 2.0.0 |
| S02-c | [#419](ISSUES-AUDIT.md#issue-419) | P0 | plan · foundation | Backlog | 2.0.0 |
| S02-d | [#338](ISSUES-AUDIT.md#issue-338) | P0 | plan · foundation | Backlog | 2.0.0 |
| S02-e | [#46](ISSUES-AUDIT.md#issue-46) | P0 | plan · partial | Backlog | 2.0.0 |
| S02-h | [#438](ISSUES-AUDIT.md#issue-438) | P1 | plan · partial | Backlog | — |
| S02-h | [#439](ISSUES-AUDIT.md#issue-439) | P1 | plan · foundation | Backlog | — |

## S03

Kontrakty wartości, danych, layoutu i platform.

| Zadanie | Issue | Priorytet | Stan audytu | GitHub Project | Target version |
| --- | --- | --- | --- | --- | --- |
| S03-a | [#194](ISSUES-AUDIT.md#issue-194) | P0 | plan · partial | Backlog | 2.0.0 |
| S03-a | [#174](ISSUES-AUDIT.md#issue-174) | P0 | plan · foundation | Backlog | 2.0.0 |
| S03-b | [#335](ISSUES-AUDIT.md#issue-335) | P0 | plan · foundation | Backlog | 2.0.0 |
| S03-b | [#175](ISSUES-AUDIT.md#issue-175) | P1 | plan · foundation | Backlog | 2.0.0 |
| S03-b | [#176](ISSUES-AUDIT.md#issue-176) | P1 | plan · foundation | Backlog | 2.0.0 |
| S03-c | [#341](ISSUES-AUDIT.md#issue-341) | P1 | plan · foundation | Backlog | 2.0.0 |
| S03-d | [#179](ISSUES-AUDIT.md#issue-179) | P0 | plan · partial | Backlog | 2.0.0 |
| S03-d | [#191](ISSUES-AUDIT.md#issue-191) | P2 | plan · foundation | Backlog | 2.0.0 |
| S03-e | [#177](ISSUES-AUDIT.md#issue-177) | P1 | plan · foundation | Backlog | 2.0.0 |
| S03-e | [#178](ISSUES-AUDIT.md#issue-178) | P1 | plan · foundation | Backlog | 2.0.0 |
| S03-e | [#404](ISSUES-AUDIT.md#issue-404) | P1 | plan · foundation | Backlog | — |
| S03-f | [#173](ISSUES-AUDIT.md#issue-173) | P2 | plan · foundation | Backlog | 2.0.0 |
| S03-f | [#172](ISSUES-AUDIT.md#issue-172) | P3 | plan · foundation | Backlog | 2.0.0 |
| S03-g | [#14](ISSUES-AUDIT.md#issue-14) | P1 | plan · foundation | Backlog | 2.0.0 |
| S03-h | [#183](ISSUES-AUDIT.md#issue-183) | P0 | plan · partial | Backlog | 2.0.0 |
| S03-h | [#309](ISSUES-AUDIT.md#issue-309) | P0 | plan · partial | Backlog | 2.0.0 |
| S03-h | [#437](ISSUES-AUDIT.md#issue-437) | P2 | plan · foundation | Backlog | — |
| S03-i | [#340](ISSUES-AUDIT.md#issue-340) | P1 | plan · foundation | Backlog | 2.0.0 |
| S03-i | [#189](ISSUES-AUDIT.md#issue-189) | P2 | plan · foundation | Backlog | 2.0.0 |
| S03-j | [#182](ISSUES-AUDIT.md#issue-182) | P2 | plan · foundation | Backlog | 2.0.0 |

## S04

Input, przewijanie, integracje i duże dane.

| Zadanie | Issue | Priorytet | Stan audytu | GitHub Project | Target version |
| --- | --- | --- | --- | --- | --- |
| S04-a | [#181](ISSUES-AUDIT.md#issue-181) | P0 | plan · partial | Backlog | 2.0.0 |
| S04-b | [#408](ISSUES-AUDIT.md#issue-408) | P0 | plan · foundation | Backlog | — |
| S04-b | [#453](ISSUES-AUDIT.md#issue-453) | P0 | plan · partial | Backlog | — |
| S04-c | [#450](ISSUES-AUDIT.md#issue-450) | P1 | plan · partial | Backlog | — |
| S04-c | [#451](ISSUES-AUDIT.md#issue-451) | P1 | plan · partial | Backlog | — |
| S04-d | [#452](ISSUES-AUDIT.md#issue-452) | P1 | plan · partial | Backlog | — |
| S04-d | [#401](ISSUES-AUDIT.md#issue-401) | P2 | plan · foundation | Backlog | — |
| S04-e | [#454](ISSUES-AUDIT.md#issue-454) | P0 | plan · foundation | Backlog | — |
| S04-e | [#449](ISSUES-AUDIT.md#issue-449) | P0 | plan · tracking | Backlog | — |
| S04-f | [#109](ISSUES-AUDIT.md#issue-109) | P2 | plan · partial | Backlog | — |
| S04-f | [#402](ISSUES-AUDIT.md#issue-402) | P1 | plan · partial | Backlog | 2.0.0 |
| S04-f | [#45](ISSUES-AUDIT.md#issue-45) | P2 | plan · partial | Backlog | 2.0.0 |
| S04-g | [#57](ISSUES-AUDIT.md#issue-57) | P1 | plan · partial | Backlog | 2.0.0 |
| S04-g | [#308](ISSUES-AUDIT.md#issue-308) | P1 | plan · foundation | Backlog | 2.0.0 |
| S04-h | [#378](ISSUES-AUDIT.md#issue-378) | P1 | plan · partial | Backlog | 2.0.0 |
| S04-h | [#354](ISSUES-AUDIT.md#issue-354) | P2 | plan · partial | Backlog | 2.0.0 |
| S04-i | [#250](ISSUES-AUDIT.md#issue-250) | P1 | plan · foundation | Backlog | 2.0.0 |
| S04-i | [#251](ISSUES-AUDIT.md#issue-251) | P1 | plan · foundation | Backlog | 2.0.0 |
| S04-i | [#351](ISSUES-AUDIT.md#issue-351) | P2 | plan · foundation | Backlog | 2.0.0 |
| S04-j | [#353](ISSUES-AUDIT.md#issue-353) | P1 | plan · partial | Backlog | 2.0.0 |

## S05

Model postępu i kontrolki progresu.

| Zadanie | Issue | Priorytet | Stan audytu | GitHub Project | Target version |
| --- | --- | --- | --- | --- | --- |
| S05-a | [#212](ISSUES-AUDIT.md#issue-212) | P0 | plan · foundation | Backlog | — |
| S05-a | [#213](ISSUES-AUDIT.md#issue-213) | P1 | plan · foundation | Backlog | — |
| S05-b | [#206](ISSUES-AUDIT.md#issue-206) | P0 | plan · foundation | Backlog | 2.0.0 |
| S05-b | [#207](ISSUES-AUDIT.md#issue-207) | P1 | plan · foundation | Backlog | 2.0.0 |
| S05-b | [#208](ISSUES-AUDIT.md#issue-208) | P1 | plan · foundation | Backlog | 2.0.0 |
| S05-c | [#209](ISSUES-AUDIT.md#issue-209) | P1 | plan · foundation | Backlog | 2.0.0 |
| S05-c | [#210](ISSUES-AUDIT.md#issue-210) | P1 | plan · foundation | Backlog | 2.0.0 |
| S05-c | [#211](ISSUES-AUDIT.md#issue-211) | P4 | plan · foundation | Backlog | 2.0.0 |
| S05-d | [#223](ISSUES-AUDIT.md#issue-223) | P0 | plan · foundation | Backlog | — |
| S05-d | [#215](ISSUES-AUDIT.md#issue-215) | P2 | plan · foundation | Backlog | — |
| S05-d | [#224](ISSUES-AUDIT.md#issue-224) | P2 | plan · foundation | Backlog | — |
| S05-d | [#225](ISSUES-AUDIT.md#issue-225) | P2 | plan · foundation | Backlog | — |
| S05-d | [#226](ISSUES-AUDIT.md#issue-226) | P2 | plan · foundation | Backlog | — |
| S05-e | [#214](ISSUES-AUDIT.md#issue-214) | P2 | plan · foundation | Backlog | — |
| S05-e | [#216](ISSUES-AUDIT.md#issue-216) | P2 | plan · foundation | Backlog | — |
| S05-e | [#217](ISSUES-AUDIT.md#issue-217) | P2 | plan · foundation | Backlog | — |
| S05-f | [#219](ISSUES-AUDIT.md#issue-219) | P2 | plan · foundation | Backlog | — |
| S05-f | [#228](ISSUES-AUDIT.md#issue-228) | P3 | plan · foundation | Backlog | — |
| S05-f | [#229](ISSUES-AUDIT.md#issue-229) | P3 | plan · foundation | Backlog | — |
| S05-f | [#231](ISSUES-AUDIT.md#issue-231) | P3 | plan · foundation | Backlog | — |
| S05-g | [#233](ISSUES-AUDIT.md#issue-233) | P2 | plan · foundation | Backlog | — |
| S05-g | [#218](ISSUES-AUDIT.md#issue-218) | P2 | plan · foundation | Backlog | — |
| S05-g | [#220](ISSUES-AUDIT.md#issue-220) | P2 | plan · foundation | Backlog | 2.0.0 |
| S05-h | [#221](ISSUES-AUDIT.md#issue-221) | P3 | plan · foundation | Backlog | — |
| S05-h | [#230](ISSUES-AUDIT.md#issue-230) | P3 | plan · foundation | Backlog | — |
| S05-h | [#232](ISSUES-AUDIT.md#issue-232) | P3 | plan · foundation | Backlog | — |
| S05-i | [#227](ISSUES-AUDIT.md#issue-227) | P3 | plan · foundation | Backlog | — |
| S05-i | [#222](ISSUES-AUDIT.md#issue-222) | P4 | plan · foundation | Backlog | — |
| S05-j | [#234](ISSUES-AUDIT.md#issue-234) | P2 | plan · foundation | Backlog | 2.0.0 |

## S06

Kompozycja aplikacji, dokumenty i kontrolki.

| Zadanie | Issue | Priorytet | Stan audytu | GitHub Project | Target version |
| --- | --- | --- | --- | --- | --- |
| S06-a | [#116](ISSUES-AUDIT.md#issue-116) | P1 | plan · foundation | Backlog | 2.0.0 |
| S06-a | [#21](ISSUES-AUDIT.md#issue-21) | P2 | plan · foundation | Backlog | 2.0.0 |
| S06-b | [#20](ISSUES-AUDIT.md#issue-20) | P1 | plan · partial | Backlog | 2.0.0 |
| S06-c | [#86](ISSUES-AUDIT.md#issue-86) | P2 | plan · partial | Backlog | 2.0.0 |
| S06-c | [#87](ISSUES-AUDIT.md#issue-87) | P2 | plan · partial | Backlog | 2.0.0 |
| S06-d | [#235](ISSUES-AUDIT.md#issue-235) | P2 | plan · foundation | Backlog | 2.0.0 |
| S06-e | [#257](ISSUES-AUDIT.md#issue-257) | P1 | plan · foundation | Backlog | 2.0.0 |
| S06-e | [#256](ISSUES-AUDIT.md#issue-256) | P2 | plan · foundation | Backlog | 2.0.0 |
| S06-e | [#254](ISSUES-AUDIT.md#issue-254) | P2 | plan · foundation | Backlog | 2.0.0 |
| S06-f | [#255](ISSUES-AUDIT.md#issue-255) | P2 | plan · foundation | Backlog | 2.0.0 |
| S06-f | [#267](ISSUES-AUDIT.md#issue-267) | P2 | plan · foundation | Backlog | — |
| S06-g | [#277](ISSUES-AUDIT.md#issue-277) | P2 | plan · foundation | Backlog | 2.0.0 |
| S06-g | [#278](ISSUES-AUDIT.md#issue-278) | P2 | plan · foundation | Backlog | 2.0.0 |
| S06-g | [#279](ISSUES-AUDIT.md#issue-279) | P2 | plan · foundation | Backlog | 2.0.0 |
| S06-h | [#280](ISSUES-AUDIT.md#issue-280) | P3 | plan · foundation | Backlog | 2.0.0 |
| S06-h | [#283](ISSUES-AUDIT.md#issue-283) | P3 | plan · foundation | Backlog | 2.0.0 |
| S06-h | [#284](ISSUES-AUDIT.md#issue-284) | P3 | plan · foundation | Backlog | 2.0.0 |
| S06-h | [#282](ISSUES-AUDIT.md#issue-282) | P2 | plan · foundation | Backlog | 2.0.0 |
| S06-i | [#288](ISSUES-AUDIT.md#issue-288) | P3 | plan · foundation | Backlog | 2.0.0 |
| S06-i | [#289](ISSUES-AUDIT.md#issue-289) | P3 | plan · foundation | Backlog | — |
| S06-i | [#292](ISSUES-AUDIT.md#issue-292) | P3 | plan · foundation | Backlog | — |

## S07

Narzędzia, dostępność i kwalifikacja kompatybilności.

| Zadanie | Issue | Priorytet | Stan audytu | GitHub Project | Target version |
| --- | --- | --- | --- | --- | --- |
| S07-a | [#44](ISSUES-AUDIT.md#issue-44) | P0 | plan · partial | Backlog | 2.0.0 |
| S07-a | [#336](ISSUES-AUDIT.md#issue-336) | P1 | plan · partial | Backlog | 2.0.0 |
| S07-b | [#59](ISSUES-AUDIT.md#issue-59) | P1 | plan · partial | Backlog | 2.0.0 |
| S07-c | [#61](ISSUES-AUDIT.md#issue-61) | P1 | plan · partial | Backlog | 2.0.0 |
| S07-c | [#364](ISSUES-AUDIT.md#issue-364) | P2 | plan · foundation | Backlog | 2.0.0 |
| S07-c | [#403](ISSUES-AUDIT.md#issue-403) | P2 | plan · partial | Backlog | 2.0.0 |
| S07-d | [#97](ISSUES-AUDIT.md#issue-97) | P1 | plan · partial | Backlog | 2.0.0 |
| S07-d | [#410](ISSUES-AUDIT.md#issue-410) | P2 | plan · partial | Backlog | 2.0.0 |
| S07-e | [#440](ISSUES-AUDIT.md#issue-440) | P1 | plan · partial | Backlog | — |
| S07-e | [#43](ISSUES-AUDIT.md#issue-43) | P2 | plan · foundation | Backlog | 2.0.0 |
| S07-f | [#486](ISSUES-AUDIT.md#issue-486) | P0 | plan · partial | Blocked | 2.0.0 |
| S07-f | [#40](ISSUES-AUDIT.md#issue-40) | P0 | plan · partial | Blocked | 2.0.0 |
| S07-g | [#555](ISSUES-AUDIT.md#issue-555) | P2 | plan · partial | Backlog | — |

## S08

Wizualizacja danych i diagramy.

| Zadanie | Issue | Priorytet | Stan audytu | GitHub Project | Target version |
| --- | --- | --- | --- | --- | --- |
| S08-a | [#188](ISSUES-AUDIT.md#issue-188) | P1 | plan · foundation | Backlog | 2.0.0 |
| S08-b | [#16](ISSUES-AUDIT.md#issue-16) | P2 | plan · foundation | Backlog | 2.0.0 |
| S08-d | [#281](ISSUES-AUDIT.md#issue-281) | P3 | plan · foundation | Backlog | 2.0.0 |
| S08-d | [#296](ISSUES-AUDIT.md#issue-296) | P3 | plan · foundation | Backlog | — |
| S08-d | [#297](ISSUES-AUDIT.md#issue-297) | P3 | plan · foundation | Backlog | — |

## S09

Zbiorcza kwalifikacja Androida i decyzja wydawnicza.

| Zadanie | Issue | Priorytet | Stan audytu | GitHub Project | Target version |
| --- | --- | --- | --- | --- | --- |
| S09-a | [#537](ISSUES-AUDIT.md#issue-537) | P1 | plan · partial | Backlog | — |
| S09-a | [#538](ISSUES-AUDIT.md#issue-538) | P1 | plan · partial | Backlog | — |
