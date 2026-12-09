# Prüfwörter: Wortliste Version v1

**Status: Entwurf, nicht freigegeben. Zur Durchsicht durch Hannes (Repo-Owner).** Solange die Liste nicht freigegeben ist, darf kein
Release mit den Prüfwörtern erscheinen; eine Änderung der Liste ist bis dahin ohne Folgen, weil noch kein Gerät mit v1 im Umlauf ist.

Die Liste hat genau 2048 Wörter. Aus der Prüfnummer eines PCs werden 6 davon abgeleitet (Ableitung: Mockup
`mockup-signierte-konfiguration.md`, Abschnitt 6). Maßgeblich ist die Datei
`src/HaelpMi.Core/Vertrauen/Pruefwoerter.v1.txt` (ein Wort pro Zeile, Index = Zeilennummer − 1, UTF-8, LF); die Tabelle unten ist nur
eine Lesehilfe und wird mit demselben Stand erzeugt.

## Festschreibung

- Version: `v1` (Teil der Kennung im Hash: `HaelpMi-Pruefwoerter-v1`).
- SHA-256 der Datei: `5f9d82484f0da8eabd748aee440d3c724b14baeaafdb7fa220fe942c670df796`. Der Wert steht in `Pruefdarstellung.WortlistePruefsumme`;
  das Programm lehnt eine abweichende Liste ab, und `PruefdarstellungTests` prüft ihn.
- **Eine Änderung an auch nur einem Wort ist eine neue Liste und bekommt die Kennung `v2`** (neue Datei, neue Kennung, neue Prüfsumme).
  `v1` bleibt unverändert, solange Geräte dieser Version im Umlauf sind.

## Auswahlregeln (so geprüft; die Tests `Wortliste_*` in `PruefdarstellungTests` erzwingen sie)

- Deutsche Hauptwörter, 4 bis 7 Buchstaben, groß geschrieben, kein Umlaut und kein ß am Wortanfang (ß kommt nirgends vor).
- Kein Wort ist Teil eines anderen Wortes der Liste.
- Zwei Wörter unterscheiden sich in mindestens zwei Buchstaben (Levenshtein-Abstand ≥ 2), auch nach einer groben Angleichung der
  Aussprache (ei = ai, eu = äu, v = f, ck = k, ph = f, Doppelbuchstaben, Auslaut b/d/g wie p/t/k und weitere).
- Keine Paare, die sich nur durch eine Pluralendung (e, en, n, s, er, se, es) unterscheiden.
- Entfernt wurden Wörter mit Gewalt-, Waffen-, Sexual- oder Notfallbezug sowie Alarmbegriffe, Namen von Personen und Ländern und
  Markennamen (Sperrliste im Erstellungsskript; die Tests prüfen eine Auswahl der Begriffe).
- Nicht geprüft werden kann maschinell: Verständlichkeit am Telefon und Anstößigkeit im Einzelfall. Das ist die Durchsicht durch Hannes.

## Bitte bei der Durchsicht beachten

- Einige Wörter sind selten (z. B. Fremd- oder Fachwörter). Bitte Wörter streichen, die ein Amtsleiter am Telefon nicht sicher versteht
  oder schreibt. Das Streichen ändert die Liste und löst `v2` aus (vor dem ersten Release unproblematisch).
- Ein ersetztes Wort muss die Auswahlregeln erfüllen; die Tests zeigen, welches Paar zu ähnlich ist.

## Die Liste (Index 1 bis 2048)

| Index, Wort | Index, Wort | Index, Wort | Index, Wort | Index, Wort | Index, Wort | Index, Wort | Index, Wort |
|---|---|---|---|---|---|---|---|
| 1. Abakus | 2. Abend | 3. Abfall | 4. Abgabe | 5. Abgang | 6. Abgas | 7. Abitur | 8. Ablauf |
| 9. Ableger | 10. Abriss | 11. Absatz | 12. Abseits | 13. Abtei | 14. Achat | 15. Achsel | 16. Adapter |
| 17. Adler | 18. Adresse | 19. Advent | 20. Aerobic | 21. Agave | 22. Agentur | 23. Ahnung | 24. Ahorn |
| 25. Akazie | 26. Akkord | 27. Akkus | 28. Akrobat | 29. Aktie | 30. Akzent | 31. Album | 32. Alge |
| 33. Alibi | 34. Alkoven | 35. Almen | 36. Almosen | 37. Alpaka | 38. Alpha | 39. Alraune | 40. Altar |
| 41. Altbau | 42. Amazone | 43. Ambos | 44. Ambra | 45. Ampere | 46. Amphore | 47. Ampulle | 48. Amsel |
| 49. Amts | 50. Amulett | 51. Analyse | 52. Ananas | 53. Anbau | 54. Anemone | 55. Anfang | 56. Angeber |
| 57. Angebot | 58. Angel | 59. Angler | 60. Angora | 61. Anhöhe | 62. Anis | 63. Anker | 64. Anlage |
| 65. Anmut | 66. Anreiz | 67. Anruf | 68. Ansicht | 69. Ansporn | 70. Anteil | 71. Antenne | 72. Antike |
| 73. Antrag | 74. Anwalt | 75. Anwesen | 76. Anzeige | 77. Anzug | 78. Apfel | 79. Apparat | 80. Appetit |
| 81. April | 82. Apsis | 83. Arbeit | 84. Archiv | 85. Arena | 86. Argwohn | 87. Arkade | 88. Armada |
| 89. Armband | 90. Armlehn | 91. Armreif | 92. Arnika | 93. Aroma | 94. Arterie | 95. Artikel | 96. Artisan |
| 97. Artist | 98. Arznei | 99. Arzt | 100. Askese | 101. Asket | 102. Aspekt | 103. Aspirin | 104. Aster |
| 105. Astlos | 106. Atelier | 107. Athlet | 108. Atlas | 109. Atoll | 110. Atrium | 111. Audienz | 112. Aufgabe |
| 113. Aufguss | 114. Auflauf | 115. Aufriss | 116. Aufruf | 117. Aufsatz | 118. Auftrag | 119. Aufzug | 120. August |
| 121. Auktion | 122. Aula | 123. Aurikel | 124. Aurora | 125. Ausbau | 126. Ausflug | 127. Ausgang | 128. Ausguck |
| 129. Auslese | 130. Auspuff | 131. Auswahl | 132. Ausweg | 133. Ausweis | 134. Auto | 135. Avocado | 136. Axiom |
| 137. Azalee | 138. Azubi | 139. Baby | 140. Bäcker | 141. Badeort | 142. Bagage | 143. Bagger | 144. Bahnhof |
| 145. Baiser | 146. Bakelit | 147. Balance | 148. Balkon | 149. Ball | 150. Balsam | 151. Bambino | 152. Bambus |
| 153. Banane | 154. Bandage | 155. Bande | 156. Bandit | 157. Banjo | 158. Bank | 159. Barbier | 160. Bariton |
| 161. Barkas | 162. Barke | 163. Baron | 164. Bart | 165. Basalt | 166. Basar | 167. Basis | 168. Bastei |
| 169. Bastion | 170. Bastler | 171. Batik | 172. Batist | 173. Batzen | 174. Bauplan | 175. Bausatz | 176. Bazille |
| 177. Beamte | 178. Bedarf | 179. Beere | 180. Befund | 181. Beginn | 182. Begriff | 183. Behörde | 184. Beifall |
| 185. Beigabe | 186. Beinahe | 187. Beitrag | 188. Beize | 189. Belag | 190. Bengel | 191. Benzin | 192. Bereich |
| 193. Bergbau | 194. Bergsee | 195. Bericht | 196. Beruf | 197. Beryll | 198. Besatz | 199. Besen | 200. Bestand |
| 201. Bestie | 202. Besuch | 203. Beton | 204. Bett | 205. Beulen | 206. Beutel | 207. Beweis | 208. Bezirk |
| 209. Bezug | 210. Biber | 211. Bidet | 212. Biegen | 213. Biegung | 214. Bilanz | 215. Bild | 216. Bilge |
| 217. Billard | 218. Bimmel | 219. Bimsen | 220. Binder | 221. Bindung | 222. Binse | 223. Biograf | 224. Biotop |
| 225. Birne | 226. Bischof | 227. Biskuit | 228. Bison | 229. Bissig | 230. Bistro | 231. Bitumen | 232. Biwak |
| 233. Blase | 234. Bläser | 235. Blauwal | 236. Blech | 237. Blei | 238. Blende | 239. Blinker | 240. Blitz |
| 241. Block | 242. Blues | 243. Bluff | 244. Blume | 245. Blusen | 246. Boden | 247. Bogie | 248. Bohne |
| 249. Bohrer | 250. Bohrung | 251. Bojar | 252. Bolero | 253. Bolide | 254. Bolzen | 255. Bonbon | 256. Bonsai |
| 257. Bonus | 258. Borax | 259. Bordüre | 260. Börse | 261. Borsten | 262. Bosheit | 263. Botanik | 264. Bottich |
| 265. Bovist | 266. Bowle | 267. Brachse | 268. Branche | 269. Braten | 270. Brause | 271. Braut | 272. Brecher |
| 273. Bremse | 274. Brezel | 275. Bridge | 276. Brief | 277. Brikett | 278. Brille | 279. Brinkel | 280. Brokat |
| 281. Bronze | 282. Brosame | 283. Brosche | 284. Brot | 285. Bruch | 286. Brücke | 287. Bruder | 288. Brunft |
| 289. Brunnen | 290. Buche | 291. Budget | 292. Büffel | 293. Bummler | 294. Bunker | 295. Bunt | 296. Bürde |
| 297. Burg | 298. Bürger | 299. Burnus | 300. Bürste | 301. Busch | 302. Butter | 303. Cabrio | 304. Cafe |
| 305. Calcium | 306. Camper | 307. Camping | 308. Campus | 309. Canyon | 310. Caravan | 311. Carport | 312. Cartoon |
| 313. Cashew | 314. Cäsium | 315. Cellist | 316. Cello | 317. Cembalo | 318. Cent | 319. Chalet | 320. Chance |
| 321. Chaos | 322. Charme | 323. Chef | 324. Chemie | 325. Chiffon | 326. Chiffre | 327. Chinaöl | 328. Chinin |
| 329. Chirurg | 330. Chor | 331. Chrom | 332. Chronik | 333. Cirrus | 334. Citrin | 335. Clinch | 336. Clique |
| 337. Clou | 338. Clown | 339. Club | 340. Cobalt | 341. Cockpit | 342. Codex | 343. Collie | 344. Cornet |
| 345. Couch | 346. Cousin | 347. Cowboy | 348. Crash | 349. Creme | 350. Dach | 351. Dahlie | 352. Dalben |
| 353. Damast | 354. Dame | 355. Dampf | 356. Damwild | 357. Datei | 358. Dattel | 359. Daumen | 360. Debatte |
| 361. Dechant | 362. Decher | 363. Dechsel | 364. Decke | 365. Defekt | 366. Defizit | 367. Dehnung | 368. Dekade |
| 369. Dekor | 370. Delfin | 371. Delta | 372. Demo | 373. Demut | 374. Denkmal | 375. Depot | 376. Derby |
| 377. Dessert | 378. Dessin | 379. Detail | 380. Diadem | 381. Dialog | 382. Diamant | 383. Diktat | 384. Dilemma |
| 385. Dill | 386. Dinar | 387. Dingo | 388. Dinkel | 389. Diode | 390. Diplom | 391. Dirndl | 392. Disco |
| 393. Diskus | 394. Distel | 395. Diwan | 396. Docht | 397. Dohle | 398. Dolmen | 399. Dolomit | 400. Domino |
| 401. Donner | 402. Donut | 403. Doppel | 404. Dorade | 405. Dorf | 406. Dorsch | 407. Dosen | 408. Dosis |
| 409. Drachen | 410. Draht | 411. Drama | 412. Drehung | 413. Dreieck | 414. Dreirad | 415. Dresch | 416. Dressur |
| 417. Drift | 418. Drittel | 419. Drops | 420. Drossel | 421. Droste | 422. Drucker | 423. Druide | 424. Dübel |
| 425. Duett | 426. Dukat | 427. Düne | 428. Dünger | 429. Dunst | 430. Duplex | 431. Dusche | 432. Dutzend |
| 433. Dynamo | 434. Ebene | 435. Eckzahn | 436. Edelmut | 437. Edikt | 438. Efeu | 439. Ehepaar | 440. Ehrgeiz |
| 441. Eibisch | 442. Eiche | 443. Eiland | 444. Eilbote | 445. Eimer | 446. Einband | 447. Einbaum | 448. Einfall |
| 449. Eingabe | 450. Eingang | 451. Einheit | 452. Einhorn | 453. Einkauf | 454. Einsatz | 455. Einwurf | 456. Eisaxt |
| 457. Eisbahn | 458. Eisbär | 459. Eklat | 460. Elan | 461. Elch | 462. Elefant | 463. Elegie | 464. Element |
| 465. Elite | 466. Elixier | 467. Ellipse | 468. Elster | 469. Emaille | 470. Emblem | 471. Emir | 472. Empfang |
| 473. Empore | 474. Emsen | 475. Endivie | 476. Energie | 477. Engpass | 478. Enkelin | 479. Enklave | 480. Ente |
| 481. Entwurf | 482. Enzian | 483. Enzym | 484. Eosin | 485. Epilog | 486. Epoche | 487. Epos | 488. Erbgut |
| 489. Erbse | 490. Erfolg | 491. Erker | 492. Erle | 493. Erlös | 494. Ernst | 495. Erntet | 496. Erpel |
| 497. Ersatz | 498. Ertrag | 499. Erwerb | 500. Erzgang | 501. Esel | 502. Eskorte | 503. Espe | 504. Essay |
| 505. Essig | 506. Estrade | 507. Estrich | 508. Etage | 509. Etat | 510. Eternit | 511. Etikett | 512. Etüde |
| 513. Exil | 514. Experte | 515. Exponat | 516. Export | 517. Extrakt | 518. Fabrik | 519. Facette | 520. Faden |
| 521. Fahrrad | 522. Fahrweg | 523. Fajita | 524. Fakir | 525. Faktor | 526. Falbel | 527. Falken | 528. Falkner |
| 529. Familie | 530. Fanfare | 531. Farbe | 532. Farbton | 533. Farmer | 534. Farn | 535. Fasan | 536. Fass |
| 537. Fäustel | 538. Fayence | 539. Februar | 540. Fechter | 541. Feldweg | 542. Felsen | 543. Fenchel | 544. Fenster |
| 545. Ferkel | 546. Ferne | 547. Fernzug | 548. Fest | 549. Fetzen | 550. Fiaker | 551. Fiasko | 552. Fibeln |
| 553. Fichte | 554. Fidibus | 555. Figur | 556. Fiktion | 557. Filiale | 558. Film | 559. Filou | 560. Filter |
| 561. Finale | 562. Finke | 563. Firma | 564. Firmung | 565. Firnis | 566. Fischer | 567. Fisole | 568. Fitness |
| 569. Flair | 570. Flakon | 571. Flamme | 572. Flanell | 573. Flaneur | 574. Flanke | 575. Flasche | 576. Flaute |
| 577. Flechte | 578. Fleck | 579. Fleder | 580. Fleisch | 581. Fliege | 582. Flinser | 583. Flinte | 584. Flirt |
| 585. Flitter | 586. Floskel | 587. Flossen | 588. Flöte | 589. Flügel | 590. Flunder | 591. Fluor | 592. Fluss |
| 593. Fohlen | 594. Fondue | 595. Fontäne | 596. Forelle | 597. Format | 598. Formel | 599. Forsche | 600. Förster |
| 601. Forum | 602. Fossil | 603. Foto | 604. Foyer | 605. Fraktur | 606. Franse | 607. Fratze | 608. Frau |
| 609. Freibad | 610. Freitag | 611. Fresko | 612. Freude | 613. Freund | 614. Frevel | 615. Frieden | 616. Frist |
| 617. Frisur | 618. Fritte | 619. Froh | 620. Frosch | 621. Frucht | 622. Frühzug | 623. Fuchs | 624. Fugen |
| 625. Füller | 626. Fundort | 627. Fundus | 628. Funk | 629. Furche | 630. Fusion | 631. Futon | 632. Gabbro |
| 633. Gabel | 634. Gagat | 635. Gala | 636. Galerie | 637. Galopp | 638. Galvano | 639. Gambe | 640. Gangway |
| 641. Gans | 642. Garage | 643. Gardine | 644. Gardist | 645. Garnele | 646. Garten | 647. Gärtner | 648. Gasherd |
| 649. Gast | 650. Gaudi | 651. Gaukler | 652. Gaul | 653. Gauner | 654. Gavotte | 655. Gazelle | 656. Gebet |
| 657. Gebirge | 658. Gebiss | 659. Geblüt | 660. Geburt | 661. Gecko | 662. Gedanke | 663. Gedicht | 664. Geduld |
| 665. Gefolge | 666. Gegner | 667. Gehalt | 668. Gehäuse | 669. Gehege | 670. Gehilfe | 671. Gehöft | 672. Gehren |
| 673. Geier | 674. Geige | 675. Geisel | 676. Geisha | 677. Gelage | 678. Gelände | 679. Gelb | 680. Gelenk |
| 681. Gemach | 682. Gemälde | 683. Gemisch | 684. Gemse | 685. Gendarm | 686. Genie | 687. Genosse | 688. Gepäck |
| 689. Gepard | 690. Gerade | 691. Gerber | 692. Gerippe | 693. Gerste | 694. Geruch | 695. Gerüst | 696. Gesang |
| 697. Gesetz | 698. Gespann | 699. Gestalt | 700. Gestell | 701. Gestüt | 702. Getue | 703. Gewand | 704. Gewebe |
| 705. Gewinn | 706. Gewürz | 707. Geysir | 708. Gigant | 709. Gilde | 710. Gilet | 711. Ginster | 712. Gipfel |
| 713. Giraffe | 714. Gischt | 715. Gitarre | 716. Glanz | 717. Glas | 718. Glatze | 719. Glaube | 720. Glimmer |
| 721. Glocke | 722. Glorie | 723. Glossar | 724. Glut | 725. Gnade | 726. Gneis | 727. Gnom | 728. Gobelin |
| 729. Gold | 730. Golfer | 731. Gondel | 732. Gong | 733. Gorilla | 734. Gospel | 735. Gotik | 736. Gouda |
| 737. Grabmal | 738. Grafik | 739. Granit | 740. Grapen | 741. Gratis | 742. Graue | 743. Graupel | 744. Gravur |
| 745. Greif | 746. Grenze | 747. Griebe | 748. Grill | 749. Grotte | 750. Grummet | 751. Grund | 752. Grunzer |
| 753. Gruppe | 754. Guano | 755. Gulasch | 756. Gulden | 757. Gummi | 758. Gurke | 759. Gurt | 760. Gürtel |
| 761. Gutshof | 762. Gymnast | 763. Gyros | 764. Habicht | 765. Hafer | 766. Haken | 767. Halfter | 768. Halm |
| 769. Haltung | 770. Händler | 771. Handy | 772. Hanf | 773. Hangar | 774. Harem | 775. Harfe | 776. Harpyie |
| 777. Hase | 778. Haufen | 779. Haupt | 780. Hausrat | 781. Hebamme | 782. Hecht | 783. Hefe | 784. Heimat |
| 785. Heimweg | 786. Heizung | 787. Helfer | 788. Helium | 789. Hemde | 790. Hering | 791. Herold | 792. Herz |
| 793. Heuer | 794. Hinge | 795. Hinweis | 796. Hippo | 797. Hirsch | 798. Hirt | 799. Hitze | 800. Hobby |
| 801. Hobel | 802. Hochmut | 803. Hohlweg | 804. Holz | 805. Honig | 806. Hopfen | 807. Hopser | 808. Horde |
| 809. Hornist | 810. Hospiz | 811. Hubraum | 812. Hufner | 813. Huhn | 814. Hummel | 815. Humor | 816. Humus |
| 817. Hurra | 818. Hütte | 819. Hydrant | 820. Hymne | 821. Ideal | 822. Idiom | 823. Idol | 824. Idylle |
| 825. Igel | 826. Iglu | 827. Ikone | 828. Iltis | 829. Imago | 830. Imbiss | 831. Imker | 832. Impfung |
| 833. Impuls | 834. Index | 835. Indigo | 836. Indium | 837. Indiz | 838. Infos | 839. Ingwer | 840. Inhalt |
| 841. Inlett | 842. Insekt | 843. Insel | 844. Intern | 845. Intrige | 846. Intro | 847. Ionen | 848. Iris |
| 849. Ironie | 850. Irrtum | 851. Istrien | 852. Jacke | 853. Jackpot | 854. Jagd | 855. Jäger | 856. Jahr |
| 857. Jammer | 858. Januar | 859. Jargon | 860. Jasmin | 861. Jaspis | 862. Jäten | 863. Jause | 864. Jeans |
| 865. Jetset | 866. Joch | 867. Jockey | 868. Jodler | 869. Joghurt | 870. Joker | 871. Joule | 872. Journal |
| 873. Juchten | 874. Judo | 875. Jugend | 876. Junge | 877. Juni | 878. Jurist | 879. Juror | 880. Kabale |
| 881. Kabbeln | 882. Kabine | 883. Käfig | 884. Kaftan | 885. Kajak | 886. Kajüte | 887. Kakadu | 888. Kakao |
| 889. Kaktus | 890. Kaliber | 891. Kalif | 892. Kalium | 893. Kalk | 894. Kalmar | 895. Kamel | 896. Kamera |
| 897. Kamille | 898. Kamin | 899. Kamm | 900. Kanal | 901. Kanarie | 902. Kandis | 903. Kanne | 904. Kantate |
| 905. Kantine | 906. Kanton | 907. Kanzel | 908. Kanzler | 909. Kapaun | 910. Kapelle | 911. Kapitän | 912. Kaplan |
| 913. Kapok | 914. Kappa | 915. Kapsel | 916. Kapuze | 917. Karaffe | 918. Karneol | 919. Karotte | 920. Karpfen |
| 921. Karren | 922. Karst | 923. Kartei | 924. Käse | 925. Kaserne | 926. Kasino | 927. Kaskade | 928. Kasper |
| 929. Kasten | 930. Katalog | 931. Kater | 932. Kattun | 933. Kaution | 934. Kauz | 935. Kaviar | 936. Kebab |
| 937. Keks | 938. Kellner | 939. Kerbel | 940. Kern | 941. Kerze | 942. Kiebitz | 943. Kiefer | 944. Kieme |
| 945. Kies | 946. Kimono | 947. Kindel | 948. Kino | 949. Kiosk | 950. Kirmes | 951. Kirsche | 952. Kissen |
| 953. Kiste | 954. Kitsch | 955. Kittel | 956. Kiwi | 957. Klafter | 958. Klammer | 959. Klang | 960. Klappe |
| 961. Klause | 962. Klavier | 963. Kleber | 964. Klee | 965. Kleid | 966. Kleinod | 967. Klette | 968. Klick |
| 969. Klient | 970. Klima | 971. Klingel | 972. Klinik | 973. Klinke | 974. Klöppel | 975. Klops | 976. Kloster |
| 977. Klotz | 978. Klumpen | 979. Klunker | 980. Knabe | 981. Knacker | 982. Knauf | 983. Knecht | 984. Kneipe |
| 985. Knie | 986. Knirps | 987. Knochen | 988. Knödel | 989. Knolle | 990. Knopf | 991. Knorpel | 992. Knospe |
| 993. Koala | 994. Koben | 995. Kobold | 996. Kobra | 997. Köder | 998. Koffein | 999. Kohl | 1000. Koje |
| 1001. Kokarde | 1002. Kokos | 1003. Kolibri | 1004. Kollege | 1005. Kolonie | 1006. Kolorit | 1007. Kolumne | 1008. Kombüse |
| 1009. Komet | 1010. Komfort | 1011. Komma | 1012. Kommode | 1013. Kompass | 1014. Kompott | 1015. Kondor | 1016. Konfekt |
| 1017. Konsul | 1018. Konto | 1019. Konzert | 1020. Kopie | 1021. Koppeln | 1022. Korb | 1023. Kordel | 1024. Kordon |
| 1025. Korken | 1026. Korona | 1027. Körper | 1028. Korsett | 1029. Korso | 1030. Kosak | 1031. Kosmos | 1032. Kost |
| 1033. Kraft | 1034. Kragen | 1035. Kralle | 1036. Kranich | 1037. Kranz | 1038. Krapfen | 1039. Krapp | 1040. Kratzer |
| 1041. Krebs | 1042. Kredit | 1043. Kreide | 1044. Kremser | 1045. Kreuz | 1046. Krieger | 1047. Krimi | 1048. Krippe |
| 1049. Kritik | 1050. Krokus | 1051. Krone | 1052. Krug | 1053. Krume | 1054. Kruste | 1055. Krypton | 1056. Kubus |
| 1057. Kuchen | 1058. Kuckuck | 1059. Kufe | 1060. Kulisse | 1061. Kumpan | 1062. Kupfer | 1063. Kupon | 1064. Kuppel |
| 1065. Kürbis | 1066. Kurier | 1067. Kurort | 1068. Kurs | 1069. Kutsche | 1070. Labor | 1071. Lachs | 1072. Ladens |
| 1073. Ladung | 1074. Lafette | 1075. Lagune | 1076. Laib | 1077. Lakai | 1078. Lakritz | 1079. Lama | 1080. Lambda |
| 1081. Lamelle | 1082. Lamento | 1083. Lampe | 1084. Lampion | 1085. Landrat | 1086. Lanolin | 1087. Lapis | 1088. Lappen |
| 1089. Laptop | 1090. Lasagne | 1091. Lasso | 1092. Lasur | 1093. Laterne | 1094. Latte | 1095. Lattich | 1096. Lauch |
| 1097. Läufer | 1098. Lauge | 1099. Layout | 1100. Legat | 1101. Legende | 1102. Legion | 1103. Lehm | 1104. Lehrer |
| 1105. Leine | 1106. Leiste | 1107. Leiter | 1108. Leitung | 1109. Lektion | 1110. Lektor | 1111. Lemming | 1112. Lemur |
| 1113. Lenker | 1114. Lenkrad | 1115. Lenz | 1116. Leopard | 1117. Lerche | 1118. Lesung | 1119. Letzte | 1120. Leuchte |
| 1121. Leumund | 1122. Lexikon | 1123. Liane | 1124. Libelle | 1125. Libero | 1126. Lied | 1127. Likör | 1128. Lilie |
| 1129. Limbus | 1130. Limone | 1131. Linde | 1132. Lineal | 1133. Lippe | 1134. Lisene | 1135. Lithium | 1136. Lizard |
| 1137. Lizenz | 1138. Lobelie | 1139. Lockruf | 1140. Lodge | 1141. Löffel | 1142. Logbuch | 1143. Logik | 1144. Lohn |
| 1145. Lombard | 1146. Lorbeer | 1147. Lore | 1148. Lorgnon | 1149. Lösch | 1150. Lotion | 1151. Lotse | 1152. Lotsin |
| 1153. Lotus | 1154. Luft | 1155. Lüftung | 1156. Luke | 1157. Lunte | 1158. Lupine | 1159. Lurch | 1160. Luxus |
| 1161. Lyra | 1162. Lyrik | 1163. Mädchen | 1164. Madonna | 1165. Maestro | 1166. Magen | 1167. Magie | 1168. Magma |
| 1169. Magnet | 1170. Mahd | 1171. Mahlgut | 1172. Mähne | 1173. Mahnmal | 1174. Maibaum | 1175. Maibock | 1176. Majoran |
| 1177. Makel | 1178. Makler | 1179. Makrele | 1180. Malerei | 1181. Malter | 1182. Malve | 1183. Mammut | 1184. Manager |
| 1185. Mandat | 1186. Mandel | 1187. Manege | 1188. Mangan | 1189. Mango | 1190. Manna | 1191. Manöver | 1192. Mantra |
| 1193. Mappe | 1194. Marabu | 1195. Marder | 1196. Marille | 1197. Marken | 1198. Markise | 1199. Markt | 1200. Marlin |
| 1201. Marmor | 1202. Maronen | 1203. Marsch | 1204. Masern | 1205. Maske | 1206. Massiv | 1207. Mastix | 1208. Matador |
| 1209. Mauer | 1210. Maus | 1211. Mazur | 1212. Medium | 1213. Meer | 1214. Meinung | 1215. Meise | 1216. Meister |
| 1217. Melasse | 1218. Melde | 1219. Melodie | 1220. Melone | 1221. Membran | 1222. Mensch | 1223. Menuett | 1224. Merino |
| 1225. Merkmal | 1226. Merkur | 1227. Merlot | 1228. Mesner | 1229. Messing | 1230. Metall | 1231. Meteor | 1232. Metrum |
| 1233. Metzger | 1234. Mikado | 1235. Mikro | 1236. Milan | 1237. Milbe | 1238. Militär | 1239. Million | 1240. Mimik |
| 1241. Mimose | 1242. Mineral | 1243. Mineur | 1244. Minus | 1245. Minute | 1246. Minze | 1247. Mispel | 1248. Mistral |
| 1249. Mitgift | 1250. Mittag | 1251. Mitte | 1252. Mittler | 1253. Mixer | 1254. Mobile | 1255. Mocca | 1256. Modell |
| 1257. Mogul | 1258. Mohair | 1259. Mokka | 1260. Molch | 1261. Molekül | 1262. Mollusk | 1263. Moment | 1264. Monarch |
| 1265. Mond | 1266. Monitor | 1267. Monokel | 1268. Monolog | 1269. Monsun | 1270. Montag | 1271. Montur | 1272. Moos |
| 1273. Moped | 1274. Moral | 1275. Morast | 1276. Morgen | 1277. Mörser | 1278. Mörtel | 1279. Mosaik | 1280. Moschus |
| 1281. Motette | 1282. Motiv | 1283. Motor | 1284. Möwe | 1285. Muffin | 1286. Mühle | 1287. Mundart | 1288. Murmel |
| 1289. Murren | 1290. Muschel | 1291. Museum | 1292. Musik | 1293. Muskat | 1294. Muskete | 1295. Müsli | 1296. Mustang |
| 1297. Muster | 1298. Mythos | 1299. Nachbar | 1300. Nachen | 1301. Nacht | 1302. Nadir | 1303. Nagel | 1304. Napf |
| 1305. Nashorn | 1306. Nebel | 1307. Negativ | 1308. Nektar | 1309. Nelke | 1310. Nenner | 1311. Neon | 1312. Nerven |
| 1313. Nester | 1314. Netto | 1315. Netz | 1316. Neubau | 1317. Neuland | 1318. Nickel | 1319. Nische | 1320. Nixe |
| 1321. Nordsee | 1322. Norm | 1323. Note | 1324. Notiz | 1325. Novelle | 1326. Novize | 1327. Nuance | 1328. Nudel |
| 1329. Nugat | 1330. Nummer | 1331. Nuss | 1332. Nutria | 1333. Nutzen | 1334. Nylon | 1335. Obelisk | 1336. Oberarm |
| 1337. Oberst | 1338. Oblate | 1339. Oboe | 1340. Obolus | 1341. Obst | 1342. Ochse | 1343. Odem | 1344. Okapi |
| 1345. Okarina | 1346. Oktav | 1347. Oktett | 1348. Oktober | 1349. Okular | 1350. Olive | 1351. Omega | 1352. Omelett |
| 1353. Omnibus | 1354. Onkel | 1355. Opal | 1356. Orakel | 1357. Orange | 1358. Orbit | 1359. Ordner | 1360. Oregano |
| 1361. Orgel | 1362. Orient | 1363. Orkan | 1364. Ornat | 1365. Ortolan | 1366. Ortung | 1367. Osmium | 1368. Ostern |
| 1369. Ostsee | 1370. Otter | 1371. Ouzo | 1372. Overall | 1373. Oxid | 1374. Ozean | 1375. Ozelot | 1376. Ozon |
| 1377. Pagaie | 1378. Pagina | 1379. Pagode | 1380. Paket | 1381. Paladin | 1382. Palast | 1383. Palette | 1384. Palme |
| 1385. Pampa | 1386. Panda | 1387. Panther | 1388. Papagei | 1389. Papier | 1390. Pappel | 1391. Paprika | 1392. Papst |
| 1393. Parade | 1394. Parfum | 1395. Park | 1396. Partie | 1397. Partner | 1398. Passat | 1399. Paste | 1400. Pastor |
| 1401. Patent | 1402. Patrone | 1403. Pauke | 1404. Pavian | 1405. Pedal | 1406. Pedant | 1407. Pelikan | 1408. Pendel |
| 1409. Pension | 1410. Pergola | 1411. Peridot | 1412. Person | 1413. Perücke | 1414. Pesto | 1415. Petunie | 1416. Pfanne |
| 1417. Pfarrer | 1418. Pfau | 1419. Pfeffer | 1420. Pfeife | 1421. Pfeiler | 1422. Pferd | 1423. Pfiff | 1424. Pflaume |
| 1425. Pflege | 1426. Pflicht | 1427. Pflug | 1428. Pfote | 1429. Pfuhl | 1430. Pfund | 1431. Pfütze | 1432. Phlox |
| 1433. Piano | 1434. Piccolo | 1435. Pickup | 1436. Pigment | 1437. Pilaw | 1438. Pilger | 1439. Pilot | 1440. Pilz |
| 1441. Pinguin | 1442. Pionier | 1443. Pirol | 1444. Pizza | 1445. Plage | 1446. Plakat | 1447. Planet | 1448. Plasma |
| 1449. Plastik | 1450. Plateau | 1451. Platin | 1452. Platz | 1453. Pleite | 1454. Plenum | 1455. Pleuel | 1456. Plissee |
| 1457. Plüsch | 1458. Podest | 1459. Poesie | 1460. Poet | 1461. Pointe | 1462. Pokal | 1463. Pökeln | 1464. Polizei |
| 1465. Polka | 1466. Polo | 1467. Polster | 1468. Pomade | 1469. Pommes | 1470. Pomp | 1471. Pony | 1472. Popcorn |
| 1473. Portal | 1474. Portier | 1475. Porto | 1476. Posaune | 1477. Posten | 1478. Pottwal | 1479. Pracht | 1480. Prahler |
| 1481. Prämie | 1482. Pranke | 1483. Präsent | 1484. Praxis | 1485. Presse | 1486. Primel | 1487. Prinz | 1488. Prisma |
| 1489. Probe | 1490. Profil | 1491. Prolog | 1492. Prophet | 1493. Prosa | 1494. Proton | 1495. Protz | 1496. Prunus |
| 1497. Psalm | 1498. Pudding | 1499. Puder | 1500. Pult | 1501. Puma | 1502. Pumpe | 1503. Punkt | 1504. Pupille |
| 1505. Purpur | 1506. Putz | 1507. Pyjama | 1508. Quader | 1509. Quadrat | 1510. Quark | 1511. Quasar | 1512. Quaste |
| 1513. Quelle | 1514. Quendel | 1515. Quirl | 1516. Quitte | 1517. Rabatt | 1518. Rabe | 1519. Radar | 1520. Radio |
| 1521. Radius | 1522. Radon | 1523. Radweg | 1524. Raffia | 1525. Rafting | 1526. Ragout | 1527. Rahmen | 1528. Rakete |
| 1529. Ranger | 1530. Ranzen | 1531. Rapsöl | 1532. Rarität | 1533. Rasier | 1534. Raspel | 1535. Rathaus | 1536. Ratsche |
| 1537. Rätsel | 1538. Raub | 1539. Raureif | 1540. Rausch | 1541. Rauten | 1542. Reaktor | 1543. Reben | 1544. Redner |
| 1545. Reede | 1546. Regal | 1547. Regatta | 1548. Regent | 1549. Regie | 1550. Rehe | 1551. Reifen | 1552. Reiher |
| 1553. Reis | 1554. Reklame | 1555. Rekord | 1556. Relais | 1557. Relief | 1558. Renke | 1559. Rentier | 1560. Requiem |
| 1561. Reserve | 1562. Reste | 1563. Rettich | 1564. Revier | 1565. Rezept | 1566. Rhombus | 1567. Richter | 1568. Ricke |
| 1569. Riffel | 1570. Ringel | 1571. Rinnsal | 1572. Risiko | 1573. Rispe | 1574. Ritual | 1575. Rivale | 1576. Rochade |
| 1577. Rock | 1578. Roggen | 1579. Rohling | 1580. Rokoko | 1581. Roller | 1582. Roman | 1583. Rose | 1584. Rosine |
| 1585. Rotauge | 1586. Rotunde | 1587. Rotwein | 1588. Route | 1589. Routine | 1590. Rubin | 1591. Ruderer | 1592. Rufer |
| 1593. Ruhm | 1594. Ruine | 1595. Rumba | 1596. Rumpel | 1597. Rumpler | 1598. Runde | 1599. Rupfen | 1600. Rüssel |
| 1601. Saatgut | 1602. Sabot | 1603. Sache | 1604. Sack | 1605. Safran | 1606. Saga | 1607. Saison | 1608. Salat |
| 1609. Salbei | 1610. Salon | 1611. Salsa | 1612. Salto | 1613. Salz | 1614. Sämann | 1615. Samba | 1616. Sämling |
| 1617. Sammler | 1618. Samstag | 1619. Sand | 1620. Sänger | 1621. Saphir | 1622. Satire | 1623. Säule | 1624. Saum |
| 1625. Sauna | 1626. Saurier | 1627. Schacht | 1628. Schaden | 1629. Schaf | 1630. Schale | 1631. Scharte | 1632. Scheck |
| 1633. Scheibe | 1634. Schemel | 1635. Schenke | 1636. Schere | 1637. Scheune | 1638. Schild | 1639. Schirm | 1640. Schleie |
| 1641. Schloss | 1642. Schluck | 1643. Schmalz | 1644. Schmied | 1645. Schnee | 1646. Schnur | 1647. Schober | 1648. Scholar |
| 1649. Schopf | 1650. Schote | 1651. Schrank | 1652. Schrift | 1653. Schuh | 1654. Schüler | 1655. Schürze | 1656. Schwabe |
| 1657. Schwan | 1658. Schwips | 1659. Seegang | 1660. Seehund | 1661. Seekuh | 1662. Seele | 1663. Segel | 1664. Segler |
| 1665. Seidel | 1666. Seil | 1667. Seite | 1668. Sekunde | 1669. Selbst | 1670. Seminar | 1671. Senat | 1672. Senf |
| 1673. Sense | 1674. Sepia | 1675. Septett | 1676. Serie | 1677. Serum | 1678. Servus | 1679. Sesam | 1680. Setzer |
| 1681. Sextant | 1682. Shampoo | 1683. Shorts | 1684. Sichel | 1685. Sieb | 1686. Siedler | 1687. Sigma | 1688. Silage |
| 1689. Silber | 1690. Silo | 1691. Simpel | 1692. Sinter | 1693. Sirup | 1694. Skala | 1695. Skelett | 1696. Skizze |
| 1697. Slalom | 1698. Smaragd | 1699. Smoking | 1700. Socke | 1701. Sofa | 1702. Solist | 1703. Sommer | 1704. Sonate |
| 1705. Sonde | 1706. Sonett | 1707. Sopran | 1708. Sorbet | 1709. Soutane | 1710. Spagat | 1711. Spalier | 1712. Spalt |
| 1713. Spange | 1714. Spanner | 1715. Spargel | 1716. Spaten | 1717. Spatz | 1718. Specht | 1719. Speise | 1720. Spender |
| 1721. Sperber | 1722. Spesen | 1723. Sphinx | 1724. Spiegel | 1725. Spinat | 1726. Spindel | 1727. Spinne | 1728. Spion |
| 1729. Spirale | 1730. Spital | 1731. Splint | 1732. Spoiler | 1733. Spore | 1734. Spott | 1735. Sprache | 1736. Spreu |
| 1737. Sprosse | 1738. Spruch | 1739. Sprung | 1740. Spüle | 1741. Spur | 1742. Stamper | 1743. Stapel | 1744. Stapler |
| 1745. Star | 1746. Stärke | 1747. Statist | 1748. Stativ | 1749. Statue | 1750. Staub | 1751. Staude | 1752. Steak |
| 1753. Stecker | 1754. Stein | 1755. Stempel | 1756. Steppe | 1757. Steuer | 1758. Steward | 1759. Stich | 1760. Stiefel |
| 1761. Stift | 1762. Stilett | 1763. Stimme | 1764. Stirn | 1765. Stock | 1766. Stollen | 1767. Stolz | 1768. Storch |
| 1769. Storno | 1770. Strahl | 1771. Strand | 1772. Strauch | 1773. Strecke | 1774. Streife | 1775. Strippe | 1776. Strom |
| 1777. Strudel | 1778. Strumpf | 1779. Student | 1780. Studio | 1781. Stufe | 1782. Stuhl | 1783. Stunde | 1784. Sturm |
| 1785. Süden | 1786. Sultan | 1787. Sülze | 1788. Sumpf | 1789. Suppe | 1790. Surfer | 1791. Symbol | 1792. Synode |
| 1793. Tabak | 1794. Tabelle | 1795. Tablett | 1796. Tabu | 1797. Tacker | 1798. Tafel | 1799. Taifun | 1800. Takt |
| 1801. Talar | 1802. Talent | 1803. Tambour | 1804. Tamtam | 1805. Tandem | 1806. Tannin | 1807. Tanz | 1808. Tapete |
| 1809. Tapfer | 1810. Tarif | 1811. Tasche | 1812. Tatze | 1813. Taube | 1814. Taucher | 1815. Taverne | 1816. Techno |
| 1817. Teig | 1818. Telefon | 1819. Teller | 1820. Tempo | 1821. Tenor | 1822. Teppich | 1823. Termin | 1824. Termite |
| 1825. Terrier | 1826. Terrine | 1827. Terzett | 1828. Text | 1829. Theater | 1830. Thema | 1831. Theorie | 1832. Therme |
| 1833. Thron | 1834. Thymian | 1835. Tiara | 1836. Tiefsee | 1837. Tiger | 1838. Timbre | 1839. Tinte | 1840. Tirade |
| 1841. Tisch | 1842. Titan | 1843. Toast | 1844. Tochter | 1845. Tofu | 1846. Toga | 1847. Tomate | 1848. Tombola |
| 1849. Tonart | 1850. Tonband | 1851. Topas | 1852. Topf | 1853. Torero | 1854. Tornado | 1855. Torte | 1856. Torwart |
| 1857. Totem | 1858. Tourist | 1859. Trabant | 1860. Trafo | 1861. Trage | 1862. Tragik | 1863. Trainer | 1864. Traktor |
| 1865. Tram | 1866. Trank | 1867. Trapez | 1868. Trauer | 1869. Trauf | 1870. Trecker | 1871. Treff | 1872. Tremolo |
| 1873. Trend | 1874. Trense | 1875. Treppe | 1876. Tresen | 1877. Tresor | 1878. Tribüne | 1879. Trieb | 1880. Trikot |
| 1881. Trinker | 1882. Tripel | 1883. Triumph | 1884. Troika | 1885. Trommel | 1886. Trompe | 1887. Tropfen | 1888. Trost |
| 1889. Trubel | 1890. Truhe | 1891. Tuareg | 1892. Tuba | 1893. Tuch | 1894. Tüftler | 1895. Tulpe | 1896. Tundra |
| 1897. Tunika | 1898. Tunnel | 1899. Tüpfel | 1900. Turban | 1901. Turbine | 1902. Türkis | 1903. Turmuhr | 1904. Turnier |
| 1905. Twist | 1906. Typus | 1907. Uferweg | 1908. Ukelei | 1909. Ukulele | 1910. Ulme | 1911. Umbau | 1912. Umhang |
| 1913. Umlauf | 1914. Umriss | 1915. Umsatz | 1916. Umweg | 1917. Umwelt | 1918. Unheil | 1919. Uniform | 1920. Union |
| 1921. Unrast | 1922. Unruh | 1923. Urkunde | 1924. Urlaub | 1925. Urne | 1926. Valuta | 1927. Vanille | 1928. Vatikan |
| 1929. Velours | 1930. Ventil | 1931. Veranda | 1932. Verband | 1933. Verdeck | 1934. Verein | 1935. Verlag | 1936. Vermerk |
| 1937. Viadukt | 1938. Vieh | 1939. Vikar | 1940. Viola | 1941. Violett | 1942. Visier | 1943. Visite | 1944. Vitamin |
| 1945. Vitrine | 1946. Vogel | 1947. Volant | 1948. Volumen | 1949. Vorhang | 1950. Vorlage | 1951. Vorsatz | 1952. Vortrag |
| 1953. Vulkan | 1954. Waage | 1955. Wachtel | 1956. Waggon | 1957. Wald | 1958. Walküre | 1959. Wallach | 1960. Walross |
| 1961. Walzer | 1962. Wäsche | 1963. Wasser | 1964. Weber | 1965. Wedel | 1966. Wegrand | 1967. Weide | 1968. Weizen |
| 1969. Welpe | 1970. Wels | 1971. Weltall | 1972. Werbung | 1973. Werft | 1974. Werk | 1975. Wermut | 1976. Westen |
| 1977. Wette | 1978. Wicken | 1979. Widder | 1980. Wiese | 1981. Wildnis | 1982. Wimper | 1983. Wind | 1984. Winzer |
| 1985. Wirbel | 1986. Wisent | 1987. Witwe | 1988. Woche | 1989. Wohnung | 1990. Wolf | 1991. Wolke | 1992. Wort |
| 1993. Wulst | 1994. Wunsch | 1995. Würfel | 1996. Wurm | 1997. Wüste | 1998. Xenon | 1999. Xylofon | 2000. Zahnrad |
| 2001. Zander | 2002. Zange | 2003. Zapfen | 2004. Zarin | 2005. Zauber | 2006. Zaun | 2007. Zebra | 2008. Zebu |
| 2009. Zeche | 2010. Zeder | 2011. Zeile | 2012. Zeisig | 2013. Zelt | 2014. Zement | 2015. Zenit | 2016. Zensur |
| 2017. Zentner | 2018. Zepter | 2019. Zettel | 2020. Ziege | 2021. Zigarre | 2022. Zimbel | 2023. Zimt | 2024. Zinn |
| 2025. Zirkel | 2026. Zirkon | 2027. Zirkus | 2028. Zitat | 2029. Zither | 2030. Zitrone | 2031. Zitrus | 2032. Zögling |
| 2033. Zollamt | 2034. Zubehör | 2035. Zucht | 2036. Zucker | 2037. Zufall | 2038. Zügel | 2039. Zunft | 2040. Zuruf |
| 2041. Zusatz | 2042. Zweck | 2043. Zweig | 2044. Zwiebel | 2045. Zwinger | 2046. Zwirn | 2047. Zwölfer | 2048. Zyklus |
