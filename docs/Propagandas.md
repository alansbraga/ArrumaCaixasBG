# Propagandas: como ligar e o que falta para ganhar dinheiro

Estado atual (publicado em https://arrumacaixas.azurewebsites.net/): o componente de propagandas existe,
mas está **desligado** (`"ativo": false` em `ArrumaCaixasBG.Blazor/wwwroot/propagandas.json`) e os três
anúncios do arquivo são só **exemplos** apontando para `example.com`.

> Este documento reúne o que foi decidido e pesquisado até agora. Regras e valores dos programas abaixo
> mudam com o tempo: **confirme nos próprios sites antes de se cadastrar**.

## 1. Como o componente funciona

- Onde aparece: no painel de progresso da tela **Organizar** (`Shared/EspacoPropaganda.razor`), enquanto
  os algoritmos rodam. Quando não há propaganda ativa, o espaço não aparece.
- A configuração é lida de `wwwroot/propagandas.json` (`Codigo/PropagandasServico.cs`).
- A propaganda **muda a cada N% de progresso** (`mudarACadaPercentual`, padrão 25: troca em 0%, 25%, 50%, 75%).
- Cada anúncio tem estes campos (`Codigo/Propaganda.cs`):

| Campo | Para que serve |
|---|---|
| `titulo`, `texto` | Texto do anúncio |
| `imagem` | Imagem opcional (caminho em `wwwroot` ou URL completa) |
| `link`, `textoLink` | Para onde o clique leva e o texto do botão |
| `tipo` | `"patrocinado"` ou `"afiliado"`: muda o rótulo mostrado ("Publicidade" ou "Link de afiliado") e o `rel` do link |
| `ativo` | Liga ou desliga só este anúncio |

- Os links saem com `rel="sponsored noopener noreferrer"` e abrem em outra aba.

## 2. Como ligar (parte técnica)

1. Em `ArrumaCaixasBG.Blazor/wwwroot/propagandas.json`, troque os exemplos pelos anúncios reais
   (links de afiliado, patrocinador, apoio) e coloque `"ativo": true` no nível de cima do arquivo.
2. Teste localmente (`dotnet run --project ArrumaCaixasBG.Blazor`) e rode uma organização para ver a
   propaganda aparecer e trocar.
3. Faça commit e publique de novo no Azure (Zip Deploy com `dotnet publish -c Release`; o perfil de
   publicação do App Service `arrumacaixas` é baixado no portal do Azure e **não deve ser commitado**).

## 3. Opções de monetização e o que fazer em cada uma

### A) Links de afiliado (mais simples; já funciona com o componente)

Você coloca o link com seu código e ganha comissão por compras feitas a partir dele. Sites para se cadastrar:

- **Amazon Associados (Brasil)**: https://associados.amazon.com.br
- **Mercado Livre Afiliados**: https://www.mercadolivre.com.br/afiliados
- **Magazine Luiza (Parceiro Magalu)**: https://www.magazinevoce.com.br
- **Shopee Afiliados**: https://affiliate.shopee.com.br
- **Redes de afiliados** (reúnem várias lojas, inclusive de jogos de tabuleiro): **Awin** https://www.awin.com
  e **Lomadee** https://www.lomadee.com
- Lojas especializadas em jogos de tabuleiro costumam ter programa próprio; vale perguntar às que você usa.

O que falta: criar a conta, ser aprovado, gerar os links e colocá-los em `propagandas.json` com `"tipo": "afiliado"`.
Mantenha o aviso de que é link de afiliado (o rótulo já é automático).

### B) Pedido de apoio (Pix, doação)

Sem aprovação de anunciante; serve para quem gostou da ferramenta. Sites:

- **Apoia.se** https://apoia.se, **Catarse** https://www.catarse.me (recorrente ou projeto)
- **Ko-fi** https://ko-fi.com e **Buy Me a Coffee** https://www.buymeacoffee.com
- ou simplesmente o seu **Pix** (chave ou QR code) numa imagem em `wwwroot`

O que falta: criar a página de apoio e colocar o link em um anúncio (`"tipo": "patrocinado"`).

### C) Patrocinador direto

Lojas e editoras de jogos pagam um valor fixo para aparecer. Exige ter público para mostrar (acessos), então
fica para depois que o site tiver uso. Coloque o anúncio em `propagandas.json`.

### D) Google AdSense (anúncios automáticos; é a parte mais trabalhosa)

Site: https://www.google.com/adsense

Pontos que já sabemos e que **limitam** o uso:

- **Não pode trocar o anúncio do AdSense sozinho a cada N% de progresso**: as regras proíbem atualizar
  anúncios por conta própria. Por isso o rodízio por percentual vale só para anúncios diretos e de afiliado.
- O AdSense costuma exigir **domínio próprio**; um endereço `*.azurewebsites.net` provavelmente não é aceito
  (confirme). Ou seja: registrar um domínio (por exemplo em https://registro.br) e apontá-lo para o App Service.
- O site precisa ter **conteúdo suficiente** e páginas de **política de privacidade** e termos.
- O AdSense usa cookies: no Brasil é preciso cumprir a **LGPD**, com aviso de cookies e consentimento.
- A aplicação é Blazor WebAssembly (uma página só): a aprovação pode ser mais difícil por haver pouco texto
  rastreável; páginas explicando como usar a ferramenta ajudam.

O que falta: domínio próprio, página de privacidade, aviso de cookies, cadastro e aprovação no AdSense e um
novo componente para o código do AdSense (o atual só mostra anúncios do `propagandas.json`).

## 4. O que fazer antes de publicar com anúncios (checklist)

- [ ] Decidir quais opções usar (A e B são as mais rápidas).
- [ ] Criar as contas e gerar os links.
- [ ] Atualizar `propagandas.json` (tirar `example.com`, colocar `"ativo": true`).
- [ ] Criar uma página de **Política de privacidade** (e de cookies, se usar AdSense).
- [ ] Se for usar AdSense: registrar domínio e apontar para o App Service.
- [ ] Testar, commitar e publicar no Azure.
- [ ] Conferir se os anúncios aparecem no site publicado e se os links levam ao lugar certo.

## 5. Dependências do projeto (licenças)

As bibliotecas conferidas são MIT, MS-PL ou Apache-2.0. **Blazor3D** e **ASB.Console** não foram verificadas;
vale conferir as licenças dessas duas antes de uso comercial. O `sardine-can` (submódulo) referencia DLLs de
solvers comerciais (CPLEX e Gurobi) que **não** são usadas pelas heurísticas do projeto.
