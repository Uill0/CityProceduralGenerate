# CityProceduralGenerate

Projeto de geração procedural de cidades em Unity. A cena de exemplo é `Assets/Scenes/SampleScene.unity` e o projeto foi criado com Unity `6000.2.14f1`.

## Abrir e gerar uma cidade

1. Abra o projeto na versão indicada do Unity e abra `Assets/Scenes/SampleScene.unity`.
2. Na Hierarchy, selecione o objeto **CityGenerate**. No componente `CityGenerate`, confira `Grid Manager` e `Settlement Prefab`; a cena de exemplo já os referencia.
3. Ajuste `Village Count` para definir quantas vilas serão distribuídas, `Min Distance` para o espaçamento sugerido, `Road Seed` para reproduzir ou variar os traçados e `Village Names` para os nomes. `Spawn On Start` precisa estar ativo para gerar automaticamente ao iniciar.
4. Pressione **Play**. As posições são calculadas no grid e as estradas crescem ao longo dos ticks iniciais. Os blocos fechados por estradas recebem casas.

O tamanho do mapa vem do `MapManager`: `chunkWidth` e `chunkDepth` multiplicados por `gridWidth` e `gridDepth`. `GridManager.tileSize` define o tamanho dos tiles. Para executar outra geração, pare e inicie o Play Mode novamente.

## Trocar casas e prédios

1. Importe o modelo 3D para `Assets/` (por exemplo, `.fbx` ou `.obj`) e aguarde o Unity importar o arquivo.
2. Transforme o modelo em Prefab arrastando-o da janela Project para uma pasta de prefabs. Ajuste escala, orientação, materiais e pivô do modelo; a posição usada para casas é o centro do tile, com `Vector3.up`.
3. Abra `Assets/Samples/CityPrefab.prefab` e selecione o componente `SettlementGrowthEngine`.
4. Em `Residential Prefabs`, substitua ou adicione os prefabs das casas. A seleção é determinística por coordenada do tile; portanto, uma lista com vários prefabs distribui variações entre as casas.
5. Salve o prefab. `Inner Block Prefabs` existe no componente, mas o preenchimento atual chama `ClaimResidential`; não é usado pelo fluxo de geração ativo.

Preserve o componente e os demais componentes de lógica existentes nos prefabs. Se substituir por um prefab de modelo novo, não é necessário adicionar scripts ao modelo das casas: o gerador instancia o visual e mantém o controle da ocupação no tile.

## Trocar as peças de estrada

1. Importe e prepare um prefab para cada formato: reta, curva, junção em T, cruzamento e ponta.
2. Na cena, selecione **RoadPlace** e localize o componente `RoadPlacer`.
3. Atribua os prefabs aos campos `Road Straight Prefab`, `Road Corner Prefab`, `Road TJunction Prefab`, `Road Crossroad Prefab` e `Road Dead End Prefab`.
4. Confira escala, pivô e orientação dos modelos. A rotação é aplicada automaticamente pelo `RoadPlacer` de acordo com as conexões com os tiles vizinhos; use como referência os prefabs em `Assets/Prefabs/Spawning/Road/RoadPrefab/`.

Os prefabs de estrada precisam manter o componente `Road` e seus `RoadNode`s, que permitem conectar as peças da malha. Para trocar somente a aparência, prefira substituir os meshes e materiais dentro dos prefabs existentes, mantendo esses componentes. Os arquivos `Road.mat`, os Shader Graphs e as imagens da pasta `Assets/Prefabs/Spawning/Road/` controlam a aparência da implementação atual baseada em materiais e sprites.

## Modelos e controle de versão

O `.gitignore` ignora pastas geradas pelo Unity e arquivos temporários, mas permite que arquivos de modelos 3D (`.fbx`, `.obj`, `.blend`, `.dae`, `.3ds` e outros) sejam adicionados ao Git. Mantenha junto com cada asset o arquivo `.meta` criado pelo Unity para preservar suas referências em cenas e prefabs.

As regras de imagens pesadas, como `.png`, `.jpg`, `.psd` e `.tga`, continuam no `.gitignore`. Se um modelo depender de texturas que também precisam ser versionadas, ajuste essas regras ou adicione uma exceção específica para a pasta/arquivo de textura desejado.
