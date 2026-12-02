# Notas de engenharia da Alpha 0.2

## Origem e tecnologia

A base é o ZIP versionado em `8ad8646`. A extração trouxe os modelos C#, os fluxos do catálogo, de vinculação, sincronização e desconexão, a validação dos downloads, os scripts do compilador, o ícone e o projeto Inno Setup. A aplicação lê o mesmo `device.bin` protegido com DPAPI CurrentUser e o mesmo `downloads.json` da Alpha 0.1. O ZIP original e o manual histórico permanecem no repositório.

WPF permitiria compor o catálogo com templates e virtualização de itens. A migração exigiria substituir a camada de janela e introduzir outro caminho de renderização, incluindo composição por software em GPUs antigas. Escolhemos WinForms para preservar o cliente, usar desenho GDI+ sob demanda e manter o executável AnyCPU com o runtime do Windows. A escolha reduz dependências. A taxa de quadros e o uso de memória no Celeron E3400 ainda precisam de medição no equipamento.

## Interface e recursos locais

- A grade calcula os índices visíveis a partir da área de rolagem e desenha cartões diretamente. Títulos, gêneros e capas vêm do catálogo real. A ausência de uma capa gera iniciais do jogo.
- Uma imagem por vez é buscada e redimensionada fora da thread da interface. O cache em disco limita a 60 miniaturas JPEG por até sete dias de reutilização. Respostas com `Cache-Control: no-store` ficam fora do cache em disco. O cache de bitmaps em memória é limitado e o modo econômico dispensa as miniaturas dos cartões.
- Uma transferência é executada por vez, com buffer de 64 KiB e progresso limitado a quatro atualizações por segundo. O tempo restante usa os bytes da sessão corrente, inclusive após retomada.
- O cliente identifica o pacote por jogo, versão, link do catálogo, recurso final e validador. O cliente prioriza ETag forte, aceita Last-Modified com data de resposta pelo menos 60 segundos posterior ou exige o mesmo SHA-256 oficial ao juntar as partes sem validador HTTP. Um retorno 206 precisa corresponder ao intervalo e ao validador. Um 200 substitui o parcial. Respostas 416 ou 206 incompatíveis provocam uma tentativa integral.
- A origem do catálogo pode fornecer `sha256.windows` como 64 caracteres hexadecimais. Para releases do GitHub, o launcher consulta a API pública do repositório identificado no catálogo e procura a URL exata do arquivo. Um digest oficial inválido, divergente ou impossível de consultar nessa release bloqueia a conclusão. Na ausência de um digest publicado, o cliente identifica o hash calculado como local.
- O download só substitui o arquivo anterior após conferência e confirmação. O Windows recebe a marca de zona da Internet. A instalação recalcula o hash com o pacote bloqueado contra escrita. ZIPs são extraídos em uma pasta temporária e publicados por renomeação após validação. O limite é de 12.000 entradas e 2 GiB expandidos.
- Os manifestos de jogos gerenciados ficam em `%LOCALAPPDATA%\SMELT\Launcher\Games\{id}`. A exclusão do launcher pelo Inno Setup preserva os jogos e downloads do usuário. Ações de jogo com instalador externo são delegadas aos assistentes do Windows e do próprio editor.

## Evidências e alcance

O workflow do PR compila em Windows Server 2025, testa as APIs do cliente com respostas controladas e instala, abre e desinstala o pacote por usuário. Os testes cobrem compatibilidade de estado, DPAPI, biblioteca, autorização de dispositivo, seleção e busca, retomada e rejeição de dados, marca de zona do Windows e extração de ZIP.

O teste público opcional usa HTTPS real, não exige credenciais e gera uma captura da janela do launcher. Durante o desenvolvimento, o catálogo retornou dois jogos, a capa JPEG de Terra Brava foi decodificada e os 102.318.946 bytes de `Terra-Brava-Windows.exe` coincidiram com o digest oficial `d1d96cbb3830f7a5179e137a3a4f336c16547c2916d20df3bb1d093ad4be40fc`. O conteúdo do catálogo pode mudar entre execuções.

Validações que dependem de ambiente específico:

1. Em Windows 10 e Windows 11 de usuário final, conferir login real, MFA quando aplicável, aprovação do código, sincronização e revogação no site.
2. No Celeron E3400 com 4 GB, medir memória privada e CPU em repouso, durante rolagem e durante download. Comparar o modo econômico ligado e desligado com o mesmo catálogo.
3. Em uma máquina de teste, conferir o comportamento de instaladores de terceiros e a abertura dos jogos reais sob as proteções locais do Windows. A CI não inicia o pacote recebido do catálogo.

O instalador da alpha não possui certificado Authenticode. O SHA-256 acompanha o artefato produzido pelo Actions. Não há mecanismo de atualização automática do launcher ou dos jogos.
