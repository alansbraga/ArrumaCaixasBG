# ArrumaCaixasBG — guia para desenvolvimento (humanos e agentes de IA)

Organiza caixas de jogos de tabuleiro em prateleiras (bin packing 3D). Há um app de console (original) e um
front-end **Blazor WebAssembly** (o principal hoje), publicado em https://arrumacaixas.azurewebsites.net/.
Idioma do projeto: **português** (código, UI, commits, mensagens). Repositório: github.com/alansbraga/ArrumaCaixasBG, branch `master`.

## Convenções que evitam erro
- **Eixos**: X = Largura, Y = Altura (vertical), Z = Comprimento/Profundidade; unidades em **mm**.
  Z = 0 é a frente da prateleira; Z máximo é o fundo (parede).
- Commits em português, mensagem curta no imperativo (ex.: "Adiciona botao para inverter frente e fundo"; sem acentos no assunto).
- Submódulos: `Sharp3DBinPacking` e `sardine-can` (forks do autor). Depois de mexer neles, o ponteiro precisa ser commitado.
- Não commitar: `.PublishSettings` (tem senha do Azure), `bin/`, `obj/`, pastas de publicação.
- Sem testes automatizados no repositório: valide com build + o app no navegador (ver "Testar").

## Mapa da solução
| Projeto | Papel |
|---|---|
| `ArrumaCaixasBG.Dominio` | Modelo e regras. Sem dependência de UI/arquivo. |
| `ArrumaCaixasBG.DadosCSV` | Leitura dos CSV (`LeitorDados`), repositórios. |
| `ArrumaCaixasBG.SolucaoCaixa` / `SolucaoSardine` | Algoritmos de organização (Bin packing, Estável, Otimizado, Sardine). |
| `ArrumaCaixasBG.Benchmark` | Compara algoritmos em cenários sintéticos (aproveitamento, tempo, validade). |
| `ArrumaCaixasBG.GeraXML`, `MostrarImagens`, `ArrumaCaixasBG` | Saídas e app de console antigo. |
| `ArrumaCaixasBG.Blazor` | Front-end WASM (Radzen + Blazor3D). |

### Domínio (`ArrumaCaixasBG.Dominio`)
- `Prateleira`, `Caixa`, `CaixaArrumada` (igualdade por **Nome**). `Prateleira.Caixas` devolve **cópia do array** com as
  mesmas instâncias; `SubstituiCaixas` troca o conteúdo. `Prateleira.SemLimite` = prateleira que aceita tudo;
  `InverterFrenteFundo()` espelha em Z (Z = Profundidade − (Z + Comprimento)).
- `SemPrateleira`: área "Sem Prateleira" (caixas sobrantes), `SemLimite`, reorganizada em linhas de 1000 mm (`Reorganizar`).
- `Troca/TrocaCaixas`: troca de duas caixas. Testa as 6 rotações e posições candidatas (canto inicial/centro/canto final do
  espaço), altura = base do espaço ou altura de apoio, tolerância 1 mm, apoio mínimo 0,65, sem colisão, e quem estava
  apoiado precisa continuar apoiado. Entre prateleiras as duas precisam caber; caixa fora das prateleiras só precisa caber
  no espaço da que sai.
- `OrganizacaoInterativa` (+ `IOrganizacaoInterativa`): estado da tela Organizar (caixas livres, prateleiras livres,
  organizadas, dicionários `originais`/`vazias`), `DesfazerPrateleira`, `TrocarPorCaixaDisponivel`. `Iniciar` zera as organizadas.
- `Gravidade/`: posicionamento com gravidade. `Posicionador` (apoio, colisão; candidatos `Completo` ou `PontosExtremos`,
  automático acima de 30 caixas; critério `Contato`; `Avaliar`/`Inserir`; `Compactar`), `Empacotador` (laços de inserção com
  poda por dominância e `EmpacotarMelhorEncaixe`), `BuscaEmpacotamento` (recozimento sobre ordem, rotação e estratégia;
  caixas idênticas formam grupo), `Estrategia`/`RestricaoOrientacao` (qualquer, em pé, deitada).
- `ConfiguracaoOrganizacao` (singleton): apoio mínimo, orientação e esforço (`NivelEsforco`); lida pelos algoritmos na hora de
  arrumar e pela tela. `ISolucaoOrganizadorAsync` = solução de busca (cede a tela, cancela, recebe o esforço).
- `PlanejarTudoAsync` explora estratégias só com algoritmos rápidos e depois refaz cada prateleira com as sobras (`RefinarPlanoAsync`).

### CSV (`ArrumaCaixasBG.DadosCSV/LeitorDados.cs`)
- `LerPrateleiras(byte[])`, `LerCaixas(byte[])` → `ResultadoLeitura<T>(Itens, Erros, Avisos)`; `ConferirConjunto` avisa caixas que
  não cabem em nenhuma prateleira. Erros lançam `DadosCsvException` nos repositórios.
- Detecta separador (`;`, `,`, tab), UTF-8 com fallback Latin1 (aviso), xlsx/xls/PDF/JSON/binário, cabeçalho sem
  maiúsc./acento/espaço. Colunas: prateleiras `Nome, Altura, Largura, Profundidade[, Ordem]`; caixas
  `Nome, Comprimento, Largura, Altura[, Peso]`. Nomes duplicados = erro. Números: `12,5`, `12.5`, `1.234,5`.
- CsvHelper só tokeniza; a conversão de número é própria (`TentaNumero`). `ConfiguracaoCSV` só vale no app de console.

### Blazor (`ArrumaCaixasBG.Blazor`)
- Páginas: `Index` (/ = **Visualizar** arquivo JSON gravado, troca/inversão/gravar), `Organizar` (abas Organizar/Organizadas),
  `OrganizacaoInicio` (escolha e validação dos CSV), `ResumoLeitura`, `Ajuda` (/ajuda), `Pages/MostraCaixas/*`
  (`VisaoPrateleira` = 3D + botões Trocar/Inverter/Excluir; `TrocarCaixaDialogo`; `ListaCaixas`; `Prateleira3D`; `BuscaCaixa`).
- `Shared/Figura` e `Shared/VideoAjuda` (vídeo só aparece se `wwwroot/ajuda/como-usar.mp4` existir).
- `Codigo/`: serviços e modelos de tela. `PropagandasServico` lê `wwwroot/propagandas.json`.
- Single thread (WASM): algoritmos longos rodam em fatias para a tela não travar; AOT deixa ~15x mais rápido.
- `wwwroot/modelos/*.csv` = modelos para o usuário baixar; `wwwroot/ajuda/*.jpg` = imagens da ajuda;
  CSS próprio em `wwwroot/css/app.css` (`.visao` altura fixa, `.problemas*`, `.ajuda*`).
- Arquivo gravado: JSON `Arrumacao*.json` (download via BlazorDownloadFile).

## Comandos
```powershell
dotnet build ArrumaCaixasBG.sln
dotnet run --project ArrumaCaixasBG.Blazor/ArrumaCaixasBG.Blazor.csproj --urls http://localhost:5199   # dev (sem AOT, mais lento)
dotnet publish ArrumaCaixasBG.Blazor -c Release -o <pasta>   # AOT só no Release; leva vários minutos; precisa do workload wasm-tools-net10
```
Após mudar `.razor`/`.cs`, **reinicie** o `dotnet run`: o servidor antigo continua servindo o build velho.

## Benchmark dos algoritmos
```powershell
dotnet run -c Release --project ArrumaCaixasBG.Benchmark -- [--plano | --so-plano] [--filtro "texto|outro"] [--cenario texto] [--exp] [--perfil]
```
Cenários sintéticos (semente fixa) com validador independente de colisão, limites e apoio. `--exp` inclui as variações de
`Experimentos.cs`; `--perfil` mede a busca local (ms por iteração). Rode antes e depois de mexer em algoritmo.
Medidas de referência (uma prateleira, % do volume): Estável 84–92%, Otimizado +0,5 a +5 pontos sobre o Estável.

## Testar no navegador
1. `python scripts/servir_arquivos.py <pasta com CSV/JSON>` (CORS em 127.0.0.1:5200) e o app em localhost:5199.
2. Injete arquivos no `<input type=file>` via JS (`fetch` → `File` → `DataTransfer` → `input.files` → evento `change`).
3. Teste com CSV real e com inválidos (xlsx falso, separador errado, nome repetido, medida vazia).
- Em shells aqui, heredoc com aspas costuma falhar: use arquivos de script.

## Publicar no Azure (sem propagandas)
Destino: App Service Windows/IIS `arrumacaixas` → https://arrumacaixas.azurewebsites.net/. Método: **Zip Deploy**.
1. `git commit` + `git push`.
2. `dotnet publish ArrumaCaixasBG.Blazor -c Release -o <pasta fora do repo>`.
3. Conferir que `wwwroot/propagandas.json` tem o `"ativo": false` **geral** (o primeiro; os `true` seguintes são por anúncio).
4. `python scripts/deploy_azure.py <pasta> <arquivo .PublishSettings baixado do portal>` (usa perfil ZipDeploy; o zip = `web.config` + `wwwroot` sem `.br/.gz`).
5. Conferir (`curl`) `/`, `/ajuda`, `/modelos/Caixas.csv` e apagar a pasta publicada e o zip.
O `web.config` gerado pelo publish já reescreve para `wwwroot` e tem fallback SPA. Propagandas: ver [docs/Propagandas.md](docs/Propagandas.md)
(AdSense proíbe atualização automática por porcentagem e provavelmente exige domínio próprio).

## Ideias/pendências conhecidas
- Gravar um vídeo `wwwroot/ajuda/como-usar.mp4` (a página já o exibe se existir).
- Monetização com propagandas (docs/Propagandas.md).
