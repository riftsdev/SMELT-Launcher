# SMELT Launcher — Pacote de criação do instalador (Alpha 0.1)

Este ZIP é para o desenvolvedor, não é o instalador final. O código do Launcher anterior foi preservado.

## Gerar o instalador no Windows
1. Instale Inno Setup 6 pelo site oficial https://jrsoftware.org/isdl.php (verifique os termos da licença para o seu uso).
2. Extraia este ZIP e execute `GERAR-INSTALADOR.cmd`.
3. O resultado esperado é `release/SMELT-Setup.exe`.
4. Teste instalação, abertura, login, download e desinstalação antes de publicar. O instalador usa o perfil do usuário, não exige administrador e não apaga os downloads ao desinstalar.
5. Publique somente `SMELT-Setup.exe` no painel administrativo SMELT, em Distribuição do Launcher.

## Alternativa: GitHub Actions
Crie um repositório separado, por exemplo `SMELT-Launcher`, e envie o conteúdo da pasta incluindo `.github/workflows/build.yml`. O workflow usa um runner Windows 2025 e o Inno Setup 6. Em Actions, baixe o artefato `SMELT-Setup-Windows`, extraia o EXE e teste antes de publicar. Caso falte o compilador ou alguma referência, o build falhará em vez de publicar um arquivo incorreto.

**Limitação:** não foi possível executar o compilador Windows ou Inno Setup aqui. O EXE final ainda não foi gerado. O instalador não tem assinatura digital; não desative o antivírus ou contorne avisos de segurança.

---

# SMELT Launcher — Alpha 0.1 (Windows)

Cliente nativo WinForms, C# 5 / .NET Framework 4.5 ou superior (recomendado 4.8), sem Electron. A API do catálogo e a autorização de dispositivos são as da loja SMELT existente.

## Como gerar o EXE
1. Extraia todo o ZIP numa pasta comum.
2. No Windows 10/11, execute `GERAR-EXE.cmd`. O script usa o compilador C# do .NET Framework instalado localmente, sem instalar bibliotecas de terceiros.
3. Se compilar, será criado `dist/SMELT-Launcher.exe` e o launcher será aberto. Caso o compilador ou as referências não estejam disponíveis, o script mostrará o erro; não desative o antivírus.

**Não foi possível compilar ou executar o EXE no ambiente Linux de criação.** Este pacote contém o código-fonte e o script de compilação, não um executável pronto. O workflow opcional do GitHub Actions compila em um runner Windows, após enviar o conteúdo a um repositório próprio (preserve a pasta `.github`). O artefato aparece na aba Actions do GitHub após uma execução bem-sucedida. O binário não é assinado digitalmente.

## Conta e biblioteca
- Abra o catálogo. Para sincronizar, clique em Conectar conta.
- Confira se o código exibido no launcher coincide com o mostrado em `https://smelt.kg-digital-studio.workers.dev/launcher`. Entre na sua conta SMELT se necessário e autorize apenas o dispositivo que você iniciou.
- Volte ao aplicativo e clique em Verificar conexão. Biblioteca e favoritos são lidos da sua conta; adicione jogos pelo site.
- A autorização é de leitura, expira em 30 dias e pode ser revogada no site. O token local é protegido com Windows DPAPI (usuário atual). O launcher nunca solicita a senha do Google ou da SMELT.

## Downloads
- Os links oficiais da loja são consultados ao baixar. O launcher aceita EXE/MSI/ZIP diretos por HTTPS, até 2 GB, com progresso e cancelamento. Se o link estiver em uma página de distribuição, use Página do jogo.
- Os arquivos ficam em `%LOCALAPPDATA%\SMELT\Launcher\Downloads`, separados por ID de jogo. A lista local sinaliza quando a versão anunciada no catálogo difere da versão baixada.
- O SHA-256 calculado localmente NÃO autentica a origem do arquivo. Examine o arquivo com seu antivírus e confira o desenvolvedor antes de executar. O launcher não executa nem extrai arquivos automaticamente.
- Excluir um download remove apenas o arquivo baixado, não desinstala um jogo instalado.

## Limitações do alpha
- Requer Windows com .NET Framework e internet. Otimização para 4 GB é uma meta, não um desempenho medido.
- O login ocorre no navegador; a biblioteca é sincronizada manualmente. Não há instalação/desinstalação automatizada, atualização automática, retomada de downloads, fila, assinatura de instaladores, anti-cheat local ou confirmação de download no histórico da conta.
- O servidor de vinculação foi implantado, mas a autorização de ponta a ponta ainda deve ser testada em Windows. Nenhuma senha ou segredo do servidor faz parte deste pacote.
