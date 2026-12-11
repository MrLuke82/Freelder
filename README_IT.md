# Freelder

![Freelder icon](Freelder.png)

**Free your files. Take back control.**

[![Latest release](https://img.shields.io/github/v/release/MrLuke82/Freelder)](https://github.com/MrLuke82/Freelder/releases/latest) [![Windows build and tests](https://github.com/MrLuke82/Freelder/actions/workflows/windows.yml/badge.svg?branch=main)](https://github.com/MrLuke82/Freelder/actions/workflows/windows.yml) [![License: MIT](https://img.shields.io/badge/license-MIT-blue.svg)](LICENSE) ![Platform: Windows](https://img.shields.io/badge/platform-Windows-blue.svg)

Utility Windows leggera per analizzare file e cartelle bloccati, individuare i processi associati e risolvere problemi di accesso al filesystem.

[English](README.md) · [Novità](CHANGELOG.md)

## Download e utilizzo

[![Scarica Freelder](https://img.shields.io/badge/Scarica-Freelder-0078D4?style=for-the-badge&logo=windows&logoColor=white)](https://github.com/MrLuke82/Freelder/releases/latest)

Scarica dalla [versione più recente](https://github.com/MrLuke82/Freelder/releases/latest) `Freelder-0.3.4-Windows.zip` e `SHA256SUMS.txt`. Estrai lo ZIP e avvia `Freelder.exe` normalmente. Sono richiesti Windows 10/11 e .NET Framework 4.x. Non è necessario installare il programma né creare un account.

Trascina un file o una cartella nella finestra, oppure usa i selettori interni bilingue: consentono di scegliere anche i file in uso senza aprirne il contenuto. Esamina i risultati e gli eventuali avvisi. LIBERA! propone la chiusura normale delle applicazioni e, con una conferma distinta, l'eventuale terminazione. Per eliminare definitivamente un singolo file verificato, usa il menu contestuale. Il pulsante della lingua permette di passare all'inglese o all'italiano dopo aver riaperto Freelder.

## Screenshot

Freelder 0.3.4 su Windows, con un file di prova mantenuto aperto da Python.

| 1. Finestra principale | 2. Selettore dei file |
| --- | --- |
| ![Finestra principale di Freelder](screenshots/01-main-window.webp) | ![Selettore con il file di prova](screenshots/02-file-picker.webp) |

| 3. Blocco individuato | 4. File sbloccato |
| --- | --- |
| ![Python individuato come processo responsabile](screenshots/03-lock-detected.webp) | ![Nessun blocco rilevato e menu di eliminazione](screenshots/04-lock-released.webp) |

L'ultima immagine mostra il file senza blocchi rilevati, non la sua eliminazione. L'eliminazione è un'operazione distinta e definitiva.

## Sicurezza

Salva il lavoro prima di chiudere processi. L'eliminazione non usa il cestino e non è prevista la cancellazione delle cartelle. L'analisi può essere incompleta; i blocchi possono cambiare. Le directory reparse point non vengono attraversate. L'eliminazione dei file di sola lettura dipende dal filesystem. I risultati annullati non consentono operazioni distruttive. Alcune chiamate native possono ritardare l'annullamento. I report possono contenere percorsi locali e nomi dei processi: controllali prima di condividerli.

Freelder non modifica Defender né altri strumenti di protezione di Windows. Le compilazioni non firmate possono essere analizzate da Windows. Non ignorare eventuali segnalazioni di minacce. Il controllo SHA-256 verifica l'integrità rispetto all'impronta pubblicata, non la sicurezza del software.

## Compilazione dai sorgenti

Avvia `Test_Freelder.cmd` (96 controlli previsti, `Failures: 0`), `Build_Freelder.cmd` e `Verify_Freelder.cmd`. In alternativa esegui `Package_Freelder.cmd`: esegue le tre procedure e genera il pacchetto portatile e il checksum nella cartella `dist`. Non distribuire i file se una procedura fallisce.

Per le verifiche manuali usa esclusivamente dati di prova e consulta `TEST_MANUALI.txt`. Non servono librerie esterne.

Licenza MIT: vedi `LICENSE`.
