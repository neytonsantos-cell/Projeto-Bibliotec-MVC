
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Projeto_Bibliotec_MVC_tarde.Data;
using Projeto_Bibliotec_MVC_tarde.Models;
using Projeto_Bibliotec_MVC_tarde.ViewModels;

namespace Projeto_Bibliotec_MVC_tarde.Controllers;

[Authorize(Roles = "Administrador")]
public class UsuarioController : Controller
{
    private readonly AppDbContext _context;

    // Permite acessar as informações do ambiente da aplicação, como o caminho da pasta wwwroot
    private readonly IWebHostEnvironment _environment;
    private readonly IPasswordHasher<Usuario> _passwordHasher;

    public UsuarioController(
        AppDbContext context,
        IWebHostEnvironment environment,
        IPasswordHasher<Usuario> passwordHasher)
    {
        _context = context;
        _environment = environment;
        _passwordHasher = passwordHasher;
    }

    // carrega os cursos cadastrados no banco de dados
    // ViewBag -> utiliza tipagem dinâmica, permitindo criar e acessar as propriedades sem precisar realizar uma conversão explícita de tipo.
    private async Task CarregarCursos()
    {
        ViewBag.Cursos = await _context.Curso
            .OrderBy(c => c.Nome)
            .ToListAsync();
    }

    [HttpGet]
    public async Task<IActionResult> Cadastrar()
    {
        // carrega os cursos cadastrados
        await CarregarCursos();

        // retorna a view com uma viewmodel vazia
        // por boas práticas, é legal retornar a view model para garantir que o model seja inicializado
        // instanciando o objeto CadastrarUsuarioViewModel
        return View(new CadastrarUsuarioViewModel());
    }

    [HttpPost]
    public async Task<IActionResult> Cadastrar(CadastrarUsuarioViewModel model)
    {
        if (model.TipoUsuario != "Aluno" && model.TipoUsuario != "Administrador")
        {
            ModelState.AddModelError("TipoUsuario", "Tipo de usuário inválido.");
        }

        bool emailExiste = await _context.Usuario.AnyAsync(u => u.Email == model.Email);

        if (emailExiste)
        {
            ModelState.AddModelError("Email", "Este e-mail já está cadastrado.");
        }

        // valida campos específicos de aluno
        if (model.TipoUsuario == "Aluno")
        {
            // valida se o campo está vazio ou se possui espaços em branco
            if (string.IsNullOrWhiteSpace(model.Matricula))
            {
                ModelState.AddModelError("Matricula", "Informe a matrícula.");
            }
            else
            {
                bool matriculaExiste = await _context.Aluno.AnyAsync(a => a.Matricula == model.Matricula);

                if (matriculaExiste)
                {
                    ModelState.AddModelError("Matricula", "Esta matrícula já está cadastrada.");
                }
            }

            if (!model.DataNascimento.HasValue)
            {
                ModelState.AddModelError("DataNascimento", "Informe a data de nascimento.");
            }
            else if (model.DataNascimento.Value >= DateOnly.FromDateTime(DateTime.Today))
            {
                ModelState.AddModelError("DataNascimento", "Data de nascimento inválida.");
            }

            bool cursoExiste = await _context.Curso.AnyAsync(c => c.IdCurso == model.IdCurso);

            if (!cursoExiste)
            {
                ModelState.AddModelError("IdCurso", "Selecione um curso válido.");
            }
        }
        //Valida os campos específicos do ADM
        if (model.TipoUsuario == "Administrador")
        {
            if (string.IsNullOrWhiteSpace(model.NIF))
            {
                ModelState.AddModelError("NIF", "Informe o NIF.");
            }
            else
            {
                bool nifExiste = await _context.Administrador.AnyAsync(a => a.NIF == model.NIF);
                if (nifExiste)
                {
                    ModelState.AddModelError("NIF", "Este NIF já está cadastrado.");
                }
            }
        }
        //Verifica a extensão da foto
        if (model.Foto != null)
        {
            // obtem a extensão do arquivo e converte para letras minusculas
            var extensao = Path.GetExtension(model.Foto.FileName).ToLower();
            string[] extensoesPermitidas = { ".jpg", ".jpeg", ".png", ".webp" };
            //Verifica se a extensão do arquivo está entre as permitidas
            if (!extensoesPermitidas.Contains(extensao))
            {
                ModelState.AddModelError("Foto", "Formato de imagem inválido.");
            }
        }
        if (!ModelState.IsValid)
        {
            // temos que carregar os cursos novamente pois o viewbag não mantem os dados entre as requisições
            // para preencher o dropdown 
            await CarregarCursos();
            return View(model);
        }
        Usuario usuario = new Usuario
        {
            Nome = model.Nome,
            Email = model.Email,
            DataCadastro = DateTime.Now,
            Excluido = false
        };
        //Gera o hash da senha
        usuario.Senha = _passwordHasher.HashPassword(usuario, model.Senha);
        if (model.Foto != null)
        {
            // wwwroot/imgs/usuarios
            // Define a pasta omde as fotos serão armazenadas
            // _environment.WebRootPath: retorna o caminho da pasta wwwroot
            // Path.Combine(): combina as partes do caminho, utilizando separadores do sistema operacional
            // "imgs", "usuarios": são as subpastas onde as imagens serão armazenadas
            var pasta = Path.Combine(_environment.WebRootPath, "imgs", "usuarios");
            // Cria a pasta se ela não existir
            Directory.CreateDirectory(pasta);
            // Obtem a extensão da imagem que já validamos
            var extensao = Path.GetExtension(model.Foto.FileName).ToLower();
            var nomeArquivo = Guid.NewGuid().ToString() + extensao;
            /// Monta o caminho completo do arquivo
            var caminho = Path.Combine(pasta, nomeArquivo);
            // Salva a imagem
            // FileStream(): classe utilizada para manipular arquivos
            // FileMode.Create: cria um novo arquivo ou substitui um arquivo existente
            using (var stream = new FileStream(caminho, FileMode.Create))
            {
                // CopyToAsync(stream): copia os dados do arquivo para o stream

                await model.Foto.CopyToAsync(stream);
            }
            //Define o caminho da foto no banco de dados
            usuario.CaminhoFoto = "/imgs/usuarios/" + nomeArquivo;
        }
        //adiciona o susuáio ao contexto
        _context.Usuario.Add(usuario);

        //Cria o registro especifico do aluno
        if (model.TipoUsuario == "Aluno")
        {
            Aluno aluno = new Aluno
            {
                IdAlunoNavigation = usuario,
                Matricula = model.Matricula!,
                Celular = model.Celular,
                DataNascimento = model.DataNascimento!.Value,
                IdCurso = model.IdCurso!.Value,
                EmailVerificado = false

            };
            _context.Aluno.Add(aluno);
        }
        if (model.TipoUsuario == "Admistrador")
        {
            Administrador administrador = new Administrador
            {
                IdAdministradorNavigation = usuario,
                NIF = model.NIF!,
                NivelAcesso = 1
            };
            _context.Administrador.Add(administrador);
        }
        await _context.SaveChangesAsync();
        TempData["Sucesso"] = "Usuário cadastrado com sucesso!";
        return RedirectToAction("Index");
    }

    [HttpGet]
    public async Task<IActionResult> Index(string? busca, int? idCurso, string? tipoUsuario, bool? excluido)
    {
        // Cria a consulta dos usuários e seus relacionamentos (JOIN)
        var consulta = _context.Usuario.Include(u => u.Aluno).
                                            // ThenInclude: carrega um relacionamento direto da entidade incluida anteriormente (Aluno)
                                            ThenInclude(a => a!.IdCursoNavigation)
                                        .Include(u => u.Administrador)
                                        //AsQueryable(): Permite  construir a consulta antes de executá-la
                                        .AsQueryable();
        if (!string.IsNullOrWhiteSpace(busca))
        {
            consulta = consulta.Where(u =>
                u.Nome.Contains(busca) ||
                u.Email.Contains(busca) ||
                (u.Aluno != null &&
                    u.Aluno.IdAlunoNavigation.Nome.Contains(busca))
                );
        }
        if (idCurso.HasValue)
        {
            consulta = consulta.Where(u =>
                u.Aluno != null &&
                u.Aluno.IdCurso == idCurso.Value
            );
        }
        if (tipoUsuario == "Aluno")
        {
            consulta = consulta.Where(u =>
                u.Aluno != null
            );
        }
        else if (tipoUsuario == "Administrador")
        {
            consulta = consulta.Where(u =>
                u.Administrador != null
            );
        }
        if (excluido.HasValue)
        {
            consulta = consulta.Where(u =>
                u.Excluido == excluido.Value
            );
        }
        await CarregarCursos();
        ViewBag.Busca = busca;
        ViewBag.IdCurso = idCurso;
        ViewBag.TipoUsuario = tipoUsuario;
        ViewBag.Excluido = excluido;
        // Executa a consulta e ordena por nome
        var usuarios = await consulta
            .OrderBy(u => u.Nome)
            .ToListAsync();
        return View(usuarios);
        
    }
}