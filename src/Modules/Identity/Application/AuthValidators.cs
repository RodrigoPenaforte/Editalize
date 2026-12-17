using FluentValidation;

namespace Editalize.Modules.Identity.Application;

public sealed class RegisterRequestValidator : AbstractValidator<RegisterRequest>
{
    public RegisterRequestValidator()
    {
        RuleFor(request => request.Name)
            .NotEmpty().WithMessage("Informe o nome.")
            .MinimumLength(2).WithMessage("O nome precisa ter pelo menos 2 caracteres.")
            .MaximumLength(100).WithMessage("O nome pode ter no máximo 100 caracteres.");

        RuleFor(request => request.Email)
            .NotEmpty().WithMessage("Informe o e-mail.")
            .EmailAddress().WithMessage("Informe um e-mail válido.");

        RuleFor(request => request.Password)
            .NotEmpty().WithMessage("Informe a senha.")
            .MinimumLength(8).WithMessage("A senha precisa ter pelo menos 8 caracteres.")
            .Matches("[A-Z]").WithMessage("A senha precisa ter uma letra maiúscula.")
            .Matches("[a-z]").WithMessage("A senha precisa ter uma letra minúscula.")
            .Matches("[0-9]").WithMessage("A senha precisa ter um número.")
            .Matches("[^a-zA-Z0-9]").WithMessage("A senha precisa ter um caractere especial.");

        RuleFor(request => request.PasswordConfirmation)
            .Equal(request => request.Password).WithMessage("A confirmação da senha não confere.");
    }
}

public sealed class LoginRequestValidator : AbstractValidator<LoginRequest>
{
    public LoginRequestValidator()
    {
        RuleFor(request => request.Email).NotEmpty().WithMessage("Informe o e-mail.");
        RuleFor(request => request.Password).NotEmpty().WithMessage("Informe a senha.");
    }
}

public sealed class EmailRequestValidator : AbstractValidator<EmailRequest>
{
    public EmailRequestValidator()
    {
        RuleFor(request => request.Email)
            .NotEmpty().WithMessage("Informe o e-mail.")
            .EmailAddress().WithMessage("Informe um e-mail válido.");
    }
}

public sealed class ConfirmEmailRequestValidator : AbstractValidator<ConfirmEmailRequest>
{
    public ConfirmEmailRequestValidator()
    {
        RuleFor(request => request.UserId).NotEmpty().WithMessage("Informe a conta.");
        RuleFor(request => request.Code).NotEmpty().WithMessage("Informe o código.");
    }
}

public sealed class ResetPasswordRequestValidator : AbstractValidator<ResetPasswordRequest>
{
    public ResetPasswordRequestValidator()
    {
        RuleFor(request => request.UserId).NotEmpty().WithMessage("Informe a conta.");
        RuleFor(request => request.Code).NotEmpty().WithMessage("Informe o código.");
        RuleFor(request => request.Password)
            .NotEmpty().WithMessage("Informe a senha.")
            .MinimumLength(8).WithMessage("A senha precisa ter pelo menos 8 caracteres.")
            .Matches("[A-Z]").WithMessage("A senha precisa ter uma letra maiúscula.")
            .Matches("[a-z]").WithMessage("A senha precisa ter uma letra minúscula.")
            .Matches("[0-9]").WithMessage("A senha precisa ter um número.")
            .Matches("[^a-zA-Z0-9]").WithMessage("A senha precisa ter um caractere especial.");
        RuleFor(request => request.PasswordConfirmation)
            .Equal(request => request.Password).WithMessage("A confirmação da senha não confere.");
    }
}
