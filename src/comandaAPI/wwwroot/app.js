// O frontend é servido pela própria API: caminho relativo funciona em qualquer host.
const API_URL = '';

// Mesmo limite validado pelo servidor em ComandaRequest.
const LIMITE_TEXTO = 4000;

// ========== FETCH COM AUTO-REFRESH ==========

async function fetchWithRefresh(url, options = {}) {
    let response = await fetch(url, { ...options, credentials: 'include' });

    if (response.status === 401) {
        const refreshResponse = await fetch(API_URL + '/api/auth/refresh', {
            method: 'POST',
            credentials: 'include'
        });

        if (refreshResponse.ok) {
            response = await fetch(url, { ...options, credentials: 'include' });
        } else {
            showLoginScreen();
            return response;
        }
    }

    return response;
}

// Elementos do Login
const loginScreen = document.getElementById('loginScreen');
const comandaScreen = document.getElementById('comandaScreen');
const usernameInput = document.getElementById('username');
const passwordInput = document.getElementById('password');
const btnLogin = document.getElementById('btnLogin');
const loginStatus = document.getElementById('loginStatus');
const btnLogout = document.getElementById('btnLogout');

// Elementos da Comanda
const inputTexto = document.getElementById('inputTexto');
const contadorTexto = document.getElementById('contadorTexto');
const outputTexto = document.getElementById('outputTexto');
const btnColar = document.getElementById('btnColar');
const btnEnviar = document.getElementById('btnEnviar');
const btnPreencher = document.getElementById('btnPreencher');
const btnReimprimir = document.getElementById('btnReimprimir');
const btnCopiar = document.getElementById('btnCopiar');
const spinner = document.getElementById('spinner');
const btnEnviarText = btnEnviar.querySelector('.btn-text');
const comandaStatus = document.getElementById('comandaStatus');

// Elementos da Modal
const reviewModal = document.getElementById('reviewModal');
const btnCloseModal = document.getElementById('btnCloseModal');
const btnCancelarModal = document.getElementById('btnCancelarModal');
const btnConfirmarComanda = document.getElementById('btnConfirmarComanda');
const btnAdicionarPedido = document.getElementById('btnAdicionarPedido');
const modalStatus = document.getElementById('modalStatus');
const pedidosList = document.getElementById('pedidosList');
const editNome = document.getElementById('editNome');
const editValor = document.getElementById('editValor');
const editFormaPagamento = document.getElementById('editFormaPagamento');
const editEndereco = document.getElementById('editEndereco');
const mensagemOriginal = document.getElementById('mensagemOriginal');
const mensagemTexto = document.getElementById('mensagemTexto');

// Elementos do aviso antes de imprimir
const avisoModal = document.getElementById('avisoModal');
const avisoLista = document.getElementById('avisoLista');
const btnCorrigir = document.getElementById('btnCorrigir');
const btnImprimirMesmoAssim = document.getElementById('btnImprimirMesmoAssim');

// Última comanda enviada ao RawBT. Fica só na memória, para não guardar dados de clientes no aparelho.
let ultimaImpressao = null;

// ========== FUNÇÕES UTILITÁRIAS ==========

function showStatus(message, type = '', elementId = 'loginStatus') {
    const element = document.getElementById(elementId);
    element.textContent = message;
    element.className = `status-message ${type}`;
    if (type !== 'error') {
        setTimeout(() => {
            if (element.textContent === message) {
                element.textContent = '';
                element.className = 'status-message';
            }
        }, 4000);
    }
}

// ========== NAVEGAÇÃO ENTRE TELAS ==========

function showLoginScreen() {
    loginScreen.classList.add('active');
    comandaScreen.classList.remove('active');
    usernameInput.value = '';
    passwordInput.value = '';
}

function showComandaScreen() {
    loginScreen.classList.remove('active');
    comandaScreen.classList.add('active');
}

// Verifica se usuário já está logado ao carregar a página
window.addEventListener('load', async () => {
    try {
        const response = await fetchWithRefresh(API_URL + '/api/auth/user-logged', {
            method: 'GET',
            credentials: 'include'
        });

        if (!response.ok) {
            showLoginScreen()
            showStatus('Usuário não está logado.', 'error', 'loginStatus');
            return;
        }

        showComandaScreen();
    } catch (err) {
        console.error(err);
        showStatus('Erro ao verificar status do usuário', 'error', 'loginStatus');
    }
});

// ========== LOGIN ==========

btnLogin.addEventListener('click', async () => {
    const username = usernameInput.value.trim();
    const password = passwordInput.value.trim();

    if (!username || !password) {
        showStatus('Por favor, preencha usuário e senha.', 'error', 'loginStatus');
        return;
    }

    btnLogin.disabled = true;

    try {
        const response = await fetch(API_URL + '/api/auth/login', {
            method: 'POST',
            headers: {
                'Content-Type': 'application/json'
            },
            body: JSON.stringify({ username, password })
        });

        const data = await response.json();

        if (!response.ok) {
            showStatus(data.message || 'Falha ao fazer login', 'error', 'loginStatus');
            return;
        }
        showStatus('Login realizado com sucesso!', 'success', 'loginStatus');
        setTimeout(() => {
            showComandaScreen();
        }, 500);
        } catch (err) {
            console.error(err);
            showStatus('Erro ao conectar ao servidor', 'error', 'loginStatus');
        } finally {
            btnLogin.disabled = false;
        }
    });

// ========== LOGOUT ==========

btnLogout.addEventListener('click', async () => {
    try {
        const response = await fetchWithRefresh(API_URL + '/api/auth/logout', {
            method: 'POST',
            credentials: 'include'
        });
        if (response.ok) {
            definirUltimaImpressao(null);
            showLoginScreen();
            showStatus('Desconectado com sucesso', 'success', 'loginStatus');
        }
    } catch (err) {
        console.error(err);
        showStatus('Erro ao desconectar', 'error', 'loginStatus');
    }
});

// ========== COMANDA - COLAR ==========

btnColar.addEventListener('click', async () => {
    try {
        if (!navigator.clipboard || !navigator.clipboard.readText) {
            throw new Error('A API de Área de Transferência não é suportada neste navegador.');
        }
        const text = await navigator.clipboard.readText();
        inputTexto.value = text;
        atualizarContador();
        showStatus('Texto colado com sucesso!', 'success', 'comandaStatus');
    } catch (err) {
        console.error(err);
        showStatus('Falha ao colar. Verifique as permissões do navegador.', 'error', 'comandaStatus');
    }
});

// ========== COMANDA - LIMITE DE TEXTO ==========

function formatarNumero(numero) {
    return numero.toLocaleString('pt-BR');
}

function atualizarContador() {
    const tamanho = inputTexto.value.trim().length;
    contadorTexto.textContent = `${formatarNumero(tamanho)} de ${formatarNumero(LIMITE_TEXTO)} caracteres`;
    contadorTexto.classList.toggle('excedido', tamanho > LIMITE_TEXTO);
}

inputTexto.addEventListener('input', atualizarContador);
window.addEventListener('pageshow', atualizarContador); // o navegador pode restaurar o texto digitado

// ========== COMANDA - ENVIAR ==========

// Erros de validação chegam em "errors"; os demais, em "Message".
async function lerMensagemDeErro(response) {
    const erro = await response.json().catch(() => null);
    return Object.values(erro?.errors ?? {})[0]?.[0]
        || erro?.Message
        || 'Erro ao processar comanda. Tente novamente.';
}

// O texto continua na tela, e a comanda pode ser preenchida sem a IA.
function mostrarFalhaNoEnvio(mensagem) {
    showStatus(`${mensagem} Se preferir, preencha à mão.`, 'error', 'comandaStatus');
    btnPreencher.hidden = false;
}

btnEnviar.addEventListener('click', async () => {
    const textValue = inputTexto.value.trim();

    if (!textValue) {
        showStatus('Por favor, insira ou cole algum texto primeiro.', 'error', 'comandaStatus');
        inputTexto.focus();
        return;
    }

    if (textValue.length > LIMITE_TEXTO) {
        showStatus(
            `O texto tem ${formatarNumero(textValue.length)} caracteres e o limite é ${formatarNumero(LIMITE_TEXTO)}. ` +
            'Nada foi enviado: reduza o texto e tente de novo.',
            'error', 'comandaStatus');
        inputTexto.focus();
        return;
    }

    // Ativar loading
    btnEnviar.disabled = true;
    btnPreencher.hidden = true;
    spinner.style.display = 'block';
    btnEnviarText.style.display = 'none';
    comandaStatus.textContent = '';

    try {
        const response = await fetchWithRefresh(API_URL + '/api/comanda', {
            method: 'POST',
            headers: {
                'Content-Type': 'application/json'
            },
            body: JSON.stringify({ text: textValue })
        });

        // fetchWithRefresh já voltou para a tela de login
        if (response.status === 401) {
            showStatus('Sua sessão expirou. Entre novamente.', 'error', 'loginStatus');
            return;
        }

        if (!response.ok) {
            mostrarFalhaNoEnvio(await lerMensagemDeErro(response));
            return;
        }

        const data = await response.json();
        abrirRevisao(data);

        if (temPedido(data)) {
            showStatus('Processado com sucesso!', 'success', 'comandaStatus');
        } else {
            showStatus('A IA não encontrou nenhum pedido na mensagem. Preencha à mão.', 'error', 'modalStatus');
        }
    } catch (err) {
        console.error(err);
        mostrarFalhaNoEnvio('Não foi possível falar com o servidor. Verifique a conexão e tente novamente.');
    } finally {
        // Desativar loading
        btnEnviar.disabled = false;
        spinner.style.display = 'none';
        btnEnviarText.style.display = 'inline';
    }
});

btnPreencher.addEventListener('click', () => {
    comandaStatus.textContent = '';
    abrirRevisao({});
});

// ========== MODAL - ABRIR/FECHAR ==========

function abrirRevisao(comanda) {
    preencherModal(comanda);
    mensagemTexto.textContent = inputTexto.value.trim();
    mensagemOriginal.open = !temPedido(comanda); // sem pedido, o operador precisa ler a mensagem
    modalStatus.textContent = '';
    reviewModal.classList.add('active');
}

function fecharModal() {
    reviewModal.classList.remove('active');
}

btnCloseModal.addEventListener('click', fecharModal);
btnCancelarModal.addEventListener('click', fecharModal);

// Fechar modal ao clicar fora
reviewModal.addEventListener('click', (e) => {
    if (e.target === reviewModal) {
        fecharModal();
    }
});

// ========== MODAL - PREENCHER ==========

function preencherModal(comanda) {
    editNome.value = valorInformado(comanda.nome);
    editValor.value = valorInformado(comanda.valor);
    editFormaPagamento.value = valorInformado(comanda.formaDePagamento);
    editEndereco.value = valorInformado(comanda.endereço);

    pedidosList.replaceChildren();

    // Sem nenhum pedido, abre um em branco para preencher
    const pedidos = comanda.pedidos?.length > 0 ? comanda.pedidos : [null];
    pedidos.forEach(pedido => adicionarPedidoCard(pedido));
}

// Os dados do pedido vêm da mensagem do cliente. Monte os elementos pelo DOM (value e
// textContent) e nunca com HTML em string, para que o conteúdo não seja executado.

function criarInput(valor, placeholder) {
    const input = document.createElement('input');
    input.type = 'text';
    input.value = valor;
    input.placeholder = placeholder;
    return input;
}

function criarBotao(texto, classe, aoClicar) {
    const botao = document.createElement('button');
    botao.type = 'button';
    botao.className = classe;
    botao.textContent = texto;
    botao.addEventListener('click', aoClicar);
    return botao;
}

function criarGrupo(rotulo, ...elementos) {
    const grupo = document.createElement('div');
    grupo.className = 'input-group';

    const label = document.createElement('label');
    label.textContent = rotulo;

    grupo.append(label, ...elementos);
    return grupo;
}

function criarAcompanhamento(valor, placeholder) {
    const acompItem = document.createElement('div');
    acompItem.className = 'acompanhamento-item';
    acompItem.append(
        criarInput(valor, placeholder),
        criarBotao('-', 'btn-remover-acompanhamento', () => acompItem.remove())
    );
    return acompItem;
}

// O aviso antes de imprimir cita o pedido pelo número, então ele segue a ordem da tela.
function numerarPedidos() {
    pedidosList.querySelectorAll('.pedido-header h3').forEach((titulo, index) => {
        titulo.textContent = `Pedido ${index + 1}`;
    });
}

function adicionarPedidoCard(pedido = null) {
    const pedidoCard = document.createElement('div');
    pedidoCard.className = 'pedido-card';

    const header = document.createElement('div');
    header.className = 'pedido-header';
    header.append(
        document.createElement('h3'),
        criarBotao('Remover', 'btn-remover-pedido', () => {
            pedidoCard.remove();
            numerarPedidos();
        })
    );

    const itemInput = criarInput(valorInformado(pedido?.item), 'Ex: Marmita, Copo');
    itemInput.className = 'pedido-item';

    const tamanhoInput = criarInput(valorInformado(pedido?.tamanho), 'Ex: dupla, grande');
    tamanhoInput.className = 'pedido-tamanho';

    const acompList = document.createElement('div');
    acompList.className = 'acompanhamentos-list';
    acompList.append(
        ...(pedido?.acompanhamentos || []).map(acomp => criarAcompanhamento(acomp, 'Acompanhamento'))
    );

    const btnAdicionar = criarBotao('+ Adicionar Acompanhamento', 'btn-adicionar-acompanhamento', () => {
        acompList.append(criarAcompanhamento('', 'Novo acompanhamento'));
    });

    pedidoCard.append(
        header,
        criarGrupo('Item', itemInput),
        criarGrupo('Tamanho', tamanhoInput),
        criarGrupo('Acompanhamentos', acompList, btnAdicionar)
    );

    pedidosList.appendChild(pedidoCard);
    numerarPedidos();
}

btnAdicionarPedido.addEventListener('click', () => {
    adicionarPedidoCard();
});

// ========== MODAL - CONFIRMAR ==========

btnConfirmarComanda.addEventListener('click', () => {
    const comanda = coletarDadosModal();
    modalStatus.textContent = '';

    if (!temPedido(comanda)) {
        showStatus('Preencha ao menos um pedido antes de imprimir.', 'error', 'modalStatus');
        return;
    }

    const pendencias = listarPendencias(comanda);

    if (pendencias.length > 0) {
        abrirAviso(pendencias);
        return;
    }

    imprimirRevisao(comanda);
});

function coletarDadosModal() {
    const pedidos = Array.from(pedidosList.querySelectorAll('.pedido-card')).map(card => ({
        item: card.querySelector('.pedido-item').value.trim(),
        tamanho: card.querySelector('.pedido-tamanho').value.trim(),
        acompanhamentos: Array.from(card.querySelectorAll('.acompanhamento-item input'))
            .map(input => input.value.trim())
            .filter(val => val)
    }));

    return {
        nome: editNome.value.trim(),
        pedidos,
        valor: editValor.value.trim(),
        formaDePagamento: editFormaPagamento.value.trim(),
        endereço: editEndereco.value.trim()
    };
}

// ========== AVISO DE DADOS NÃO INFORMADOS ==========

function abrirAviso(pendencias) {
    avisoLista.replaceChildren(...pendencias.map(pendencia => {
        const linha = document.createElement('li');
        linha.textContent = pendencia;
        return linha;
    }));

    avisoModal.classList.add('active');
    btnCorrigir.focus();
}

function fecharAviso() {
    avisoModal.classList.remove('active');
}

btnCorrigir.addEventListener('click', fecharAviso);

btnImprimirMesmoAssim.addEventListener('click', () => {
    fecharAviso();
    imprimirRevisao(coletarDadosModal());
});

// ========== IMPRESSÃO ==========

// O RawBT não avisa o navegador se a comanda saiu no papel. Por isso as mensagens falam em
// envio, e a comanda continua disponível para imprimir de novo.
const MENSAGEM_ENVIADA = 'Comanda enviada ao RawBT. Confira se saiu no papel.';

function imprimirRevisao(comanda) {
    try {
        const texto = gerarComanda(comanda);
        enviarAoRawBT(texto);
        definirUltimaImpressao(texto);
    } catch (err) {
        console.error(err);
        showStatus('Não foi possível enviar ao RawBT. A comanda continua aqui: tente de novo.', 'error', 'modalStatus');
        return;
    }

    fecharModal();
    btnPreencher.hidden = true;
    showStatus(MENSAGEM_ENVIADA, 'success', 'comandaStatus');
}

btnReimprimir.addEventListener('click', () => {
    try {
        enviarAoRawBT(ultimaImpressao);
        showStatus(MENSAGEM_ENVIADA, 'success', 'comandaStatus');
    } catch (err) {
        console.error(err);
        showStatus('Não foi possível enviar ao RawBT. Tente de novo.', 'error', 'comandaStatus');
    }
});

function definirUltimaImpressao(texto) {
    ultimaImpressao = texto;
    btnReimprimir.hidden = !texto;
}

// gerarComanda devolve só ASCII, que é o que btoa aceita.
function enviarAoRawBT(texto) {
    window.location.href = `rawbt:base64,${btoa(texto)}`;
}
