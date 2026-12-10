# Análise dos resultados do City Benchmark

## O que a contagem de sobreposições mede

O benchmark mantém duas noções distintas de ocupação:

- **Ocupação lógica**: estado discreto de cada `GridTile` (`urbanType`, `type`, `isOccupied`, `hasResource`, `building` e `ownerSettlement`). A auditoria reconstrói quais objetos ativos estão associados a cada coordenada de tile e compara a lista com o estado do grid.
- **Ocupação geométrica**: interseção em espaço mundial dos `Bounds` dos `MeshRenderer` dos objetos. Não depende de ambos estarem atribuídos ao mesmo tile; modelos em tiles adjacentes podem ter partes que atravessam a fronteira.

Assim, `totalInvalidAcceptances: 0` e `totalOccupancyIssues: 0` significam que, segundo as regras discretas verificadas, as colocações e referências grid/cena não apresentaram os tipos de erro contados por essas métricas. Isso não implica que as malhas estejam fisicamente separadas. A geometria reprova um par quando os Bounds combinados se cruzam nos três eixos e a sobreposição em cada eixo excede `geometryOverlapTolerance` (0,02 m nos relatórios examinados). O teste usa caixas envolventes alinhadas aos eixos, não colisores nem a forma exata dos triângulos.

No relatório `city_benchmark_baseline_20261209_082623.json`, run seed 101/run 0, foram inspecionados 2.309 objetos e anotadas 34 interseções proibidas. **Todas as 34 são `Resource` × `Residential`**; não são colisões estrada × casa. Por exemplo, a árvore na célula (28,43) intersecta a casa em (28,44), com sobreposição medida de 0,816 × 0,770 × 0,047 m. Uma segunda árvore em (50,85) intersecta uma casa em (49,86), com 0,060 × 0,770 × 0,917 m. São interseções reais dos Bounds segundo o critério implementado, embora o benchmark não prove que as superfícies visíveis das malhas se penetrem nessa mesma extensão.

![Ampliações esquemáticas de duas interseções reportadas](overlap_zoom_examples.svg)

Os quadros são ampliações esquemáticas dos Bounds e dos volumes comuns medidos, não capturas renderizadas da cena. Os dados JSON guardam coordenadas e profundidades de interseção, mas não guardam mesh, transform completo nem screenshot; por isso não é possível reconstruir fielmente a silhueta visual dos modelos a partir do relatório sozinho.

## Leitura dos dois relatórios existentes

| Relatório | Seeds / runs | Recursos no grid | Layouts urbanos únicos | Sobreposições visuais | Runs aprovados |
|---|---:|---:|---:|---:|---:|
| `city_benchmark_baseline_20261209_082623.json` | 3 / 6 | 684 por run | 1 | 204 no total (34 por run) | 0/6 |
| `city_benchmark_baseline_20261209_082747.json` | 3 / 6 | 0 por run | 1 | 0 | 6/6 |

O segundo relatório não é uma repetição controlada do primeiro: a configuração de recursos mudou de 684 tiles para zero. Portanto, não se pode concluir que o algoritmo passou a evitar sobreposições. O resultado mais recente demonstra aprovação **na configuração sem recursos**, e o primeiro demonstra que a configuração com árvores detectou Bounds Tree × Residential em células vizinhas. Para atribuir uma diferença a uma mudança de algoritmo, repita os dois cenários com os mesmos parâmetros, recursos, seeds e prefabs, alterando apenas o código/condição que está sendo avaliado.

## Metodologia executada versus metodologia planejada

Os artefatos existentes comprovam uma bateria baseline com seeds `101`, `202` e `303`, duas execuções por seed, dez ticks iniciais, três vilas e regras L-System padrão (`overrideLSystemRules=false`). A segunda execução da mesma seed é usada para comparar determinismo. O campo de diversidade calcula hashes do grid urbano e do posicionamento das vilas.

Nos dois relatórios, as três seeds geraram **um único layout urbano distinto** (e um único layout de vilas). Portanto foram feitos seis runs por arquivo, mas não seis configurações urbanas independentes: houve três valores de seed, cada qual repetido duas vezes, e as seeds não mudaram o traçado urbano observado. A seed de benchmark inicializa `UnityEngine.Random` e, por padrão, é enviada ao `MapManager` como seed do bioma; já o L-System recebe `CityGenerate.roadSeed`, que permanece no valor fixo 12345, com um deslocamento determinístico por vila. Portanto, nos relatórios atuais, mudar a seed muda o insumo do mapa/bioma, mas não muda a seed base das estradas; a colocação das vilas também é determinística. O hash de diversidade compara os estados urbanos do grid e o hash de vilas, e os três valores observados coincidem.

Não há experimento de variação de regras do L-System nos resultados: o override está desligado e não existe um fator/registo de cenário de regras no JSON além dessa flag. Também não há métrica, campo, cálculo ou resultado de distância de Hamming no código/relatórios disponíveis. Logo, qualquer metodologia que prometa comparar regras alternativas ou medir distância de Hamming deve ser descrita como **plano futuro**, não como experimento realizado. Para tornar esses estudos verificáveis, cada run precisa registrar um identificador e os valores efetivos das regras/axioma, o cenário comparado, o traçado codificado e a distância (incluindo a definição usada e o tratamento de comprimentos diferentes). A contagem de layouts distintos atual pode complementar, mas não substitui, a distância de Hamming.

## Como a auditoria funciona e que erros tenta apontar

1. `CityPlacementAudit.BeginSession()` limpa e ativa os registros antes de cada run. Os pontos de instrumentação no gerador registram pedidos, coordenada pretendida e efetiva, ocupante anterior, regra aplicada, decisão e razão. O mecanismo também conta posições examinadas nas buscas de desvio.
2. O gerador consulta o tile antes de reivindicar estrada: bloqueia célula fora do mapa, não edificável ou com recurso; reutiliza estrada existente; e tenta desvios laterais quando o avanço direto falha. Construções são aceitas apenas ao preencher blocos considerados livres. Colocações em tiles inválidos geram `InvalidAcceptance`.
3. Após gerar, `CollectSceneOccupants` reúne estradas, filhos de `ResourceChunk`, construções registradas pelo hook e edifícios referenciados nos tiles. Um `HashSet` evita contar o mesmo GameObject duas vezes.
4. `MeasureReconstructedOccupancy` agrupa por coordenada. Conta conflitos com mais de um objeto na mesma célula, recursos sem `hasResource`, objetos sem correspondência em `tile.building`, elementos urbanos sem objeto ativo e divergências entre flags/tipos/owner do tile. Algumas substituições/remoções válidas são explicitamente descontadas do histórico de tentativas.
5. `MeasureGeometry` combina Bounds dos `MeshRenderer` habilitados de cada ocupante e compara pares localizados no mesmo tile ou em tiles vizinhos. Contatos de estradas ortogonalmente adjacentes são permitidos; interseções menores ou iguais à tolerância são classificadas como contatos dentro da tolerância. O restante incrementa `prohibitedOverlaps`.
6. O runner transforma métricas acima dos limites em falhas do run. A lista de anomalias tem limite de 50 entradas por relatório; a contagem total continua sendo mantida.

Essa auditoria ajuda a encontrar falhas como estrada reivindicada sobre recurso, construção colocada em célula inválida, objetos duplicados ou órfãos, referências grid/cena inconsistentes e modelos que se intersectam. Ela não é uma prova formal de correção. Depende de todos os caminhos de geração chamarem os hooks de auditoria; o fallback de leitura do grid ajuda a encontrar objetos não registrados, mas não consegue recuperar decisões históricas que não foram instrumentadas. A métrica geométrica é AABB aproximada e só compara tiles até uma célula de distância; modelos grandes que alcancem além disso podem não ser comparados. O critério também trata qualquer par incluído como proibido, inclusive recurso/casa, sem consultar intenção estética ou colisores específicos.

### Próximos passos metodológicos

- Fixar um cenário com recursos e outro sem recursos; manter ambos os relatórios versionados e comparar pares de condições equivalentes.
- Separar resultados por tipo de par (`Road×Road`, `Road×Residential`, `Resource×Residential` etc.) e decidir explicitamente quais tipos são proibidos ou permitidos.
- Registrar os parâmetros efetivos de cada run, incluindo regras L-System e seed do mapa/bioma, em vez de depender somente do asset do Inspector.
- Fazer uma bateria específica de regras alternativas e calcular distância de Hamming entre sequências/grades sob uma representação definida.
- Complementar Bounds com visualização/captura de câmera ou testes de collider para confirmar quais alarmes AABB correspondem a penetração visual perceptível.
