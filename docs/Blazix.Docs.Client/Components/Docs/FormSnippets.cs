namespace Blazix.Docs.Components.Docs;

/// <summary>The code both form guides show. The ids are the data annotations examples'.</summary>
internal static class FormSnippets
{
    public const string Modes = """
        private void Change(Action update)
        {
            update();
            if (_submitted)
            {
                _editContext.Validate();
            }
        }
        """;

    public const string Errors = """
        <Field data-invalid="@Invalid(() => _model.Email)">
            <FieldLabel for="email">Email</FieldLabel>
            <Input id="email" Type="email" Value="@_model.Email" ValueChanged="@(value => Change(() => _model.Email = value ?? ""))"
                   aria-invalid="@Invalid(() => _model.Email)" />
            <FieldError Errors="@Errors(() => _model.Email)" />
        </Field>

        @code {
            private IEnumerable<string> Errors(Expression<Func<object>> field) => _editContext.GetValidationMessages(field).Take(1);

            private string Invalid(Expression<Func<object>> field) => Errors(field).Any() ? "true" : "false";
        }
        """;

    public const string Input = """
        <Field data-invalid="@Invalid(() => _model.Username)">
            <FieldLabel for="form-annotations-input-username">Username</FieldLabel>
            <Input id="form-annotations-input-username" Value="@_model.Username" ValueChanged="@(value => Change(() => _model.Username = value ?? ""))"
                   aria-invalid="@Invalid(() => _model.Username)" placeholder="blazix" autocomplete="username" />
            <FieldDescription>This is your public display name. Must be between 3 and 10 characters. Must only contain letters, numbers, and underscores.</FieldDescription>
            <FieldError Errors="@Errors(() => _model.Username)" />
        </Field>
        """;

    public const string Textarea = """
        <Field data-invalid="@Invalid(() => _model.About)">
            <FieldLabel for="form-annotations-textarea-about">More about you</FieldLabel>
            <Textarea id="form-annotations-textarea-about" Value="@_model.About" @oninput="@(e => Change(() => _model.About = e.Value?.ToString() ?? ""))"
                      aria-invalid="@Invalid(() => _model.About)" placeholder="I'm a software engineer..." Class="min-h-[120px]" />
            <FieldDescription>Tell us more about yourself. This will be used to help us personalize your experience.</FieldDescription>
            <FieldError Errors="@Errors(() => _model.About)" />
        </Field>
        """;

    public const string Select = """
        <Field Orientation="FieldOrientation.Responsive" data-invalid="@Invalid(() => _model.Language)">
            <FieldContent>
                <FieldLabel for="form-annotations-select-language">Spoken Language</FieldLabel>
                <FieldDescription>For best results, select the language you speak.</FieldDescription>
                <FieldError Errors="@Errors(() => _model.Language)" />
            </FieldContent>
            <Select Items="Items" Name="language" Value="@_model.Language" ValueChanged="@(value => Change(() => _model.Language = value ?? ""))">
                <SelectTrigger id="form-annotations-select-language" aria-invalid="@Invalid(() => _model.Language)" Class="min-w-[120px]">
                    <SelectValue Placeholder="Select" />
                </SelectTrigger>
                <SelectContent>
                    <SelectGroup>
                        <SelectItem Value="auto">Auto</SelectItem>
                        <SelectSeparator />
                        @foreach (var language in SpokenLanguages)
                        {
                            <SelectItem @key="language.Value" Value="@language.Value">@language.Label</SelectItem>
                        }
                    </SelectGroup>
                </SelectContent>
            </Select>
        </Field>
        """;

    public const string Checkbox = """
        <FieldSet data-invalid="@Invalid(() => _model.Tasks)">
            <FieldLegend Variant="FieldLegendVariant.Label">Tasks</FieldLegend>
            <FieldDescription>Get notified when tasks you&apos;ve created have updates.</FieldDescription>
            <FieldGroup data-slot="checkbox-group">
                @foreach (var task in TaskOptions)
                {
                    <Field @key="task.Id" Orientation="FieldOrientation.Horizontal" data-invalid="@Invalid(() => _model.Tasks)">
                        <Checkbox id="@($"form-annotations-checkbox-{task.Id}")" Name="tasks" aria-invalid="@Invalid(() => _model.Tasks)"
                                  Checked="@_model.Tasks.Contains(task.Id)" CheckedChanged="@(value => Change(() => ToggleTask(task.Id, value)))" />
                        <FieldLabel for="@($"form-annotations-checkbox-{task.Id}")" Class="font-normal">@task.Label</FieldLabel>
                    </Field>
                }
            </FieldGroup>
        </FieldSet>
        <FieldError Errors="@Errors(() => _model.Tasks)" />

        @code {
            private void ToggleTask(string id, bool selected) =>
                _model.Tasks = selected ? [.. _model.Tasks, id] : [.. _model.Tasks.Where(task => task != id)];
        }
        """;

    public const string RadioGroup = """
        <FieldSet data-invalid="@Invalid(() => _model.Plan)">
            <FieldLegend>Plan</FieldLegend>
            <FieldDescription>You can upgrade or downgrade your plan at any time.</FieldDescription>
            <RadioGroup Name="plan" Value="@_model.Plan" ValueChanged="@(value => Change(() => _model.Plan = value ?? ""))">
                @foreach (var plan in Plans)
                {
                    <FieldLabel @key="plan.Id" for="@($"form-annotations-radiogroup-{plan.Id}")">
                        <Field Orientation="FieldOrientation.Horizontal" data-invalid="@Invalid(() => _model.Plan)">
                            <FieldContent>
                                <FieldTitle>@plan.Title</FieldTitle>
                                <FieldDescription>@plan.Description</FieldDescription>
                            </FieldContent>
                            <RadioGroupItem Value="@plan.Id" id="@($"form-annotations-radiogroup-{plan.Id}")" aria-invalid="@Invalid(() => _model.Plan)" />
                        </Field>
                    </FieldLabel>
                }
            </RadioGroup>
            <FieldError Errors="@Errors(() => _model.Plan)" />
        </FieldSet>
        """;

    public const string Switch = """
        <Field Orientation="FieldOrientation.Horizontal" data-invalid="@Invalid(() => _model.TwoFactor)">
            <FieldContent>
                <FieldLabel for="form-annotations-switch-twoFactor">Multi-factor authentication</FieldLabel>
                <FieldDescription>Enable multi-factor authentication to secure your account.</FieldDescription>
                <FieldError Errors="@Errors(() => _model.TwoFactor)" />
            </FieldContent>
            <Switch id="form-annotations-switch-twoFactor" Name="twoFactor" Checked="@_model.TwoFactor"
                    CheckedChanged="@(value => Change(() => _model.TwoFactor = value))" aria-invalid="@Invalid(() => _model.TwoFactor)" />
        </Field>
        """;

    public const string Reset = """
        <EditForm @key="_editContext" EditContext="_editContext" OnSubmit="Submit">
            ...
        </EditForm>
        <Button Type="ButtonType.Button" Variant="ButtonVariant.Outline" @onclick="Reset">Reset</Button>

        @code {
            private void Reset()
            {
                _model = new BugReport();
                _editContext = new EditContext(_model);
                _submitted = false;
            }
        }
        """;

    public const string ArrayStructure = """
        <FieldSet Class="gap-4">
            <FieldLegend Variant="FieldLegendVariant.Label">Email Addresses</FieldLegend>
            <FieldDescription>Add up to 5 email addresses where we can contact you.</FieldDescription>
            <FieldGroup Class="gap-4">
                @for (var index = 0; index < _model.Emails.Count; index++)
                {
                    var id = $"form-annotations-array-email-{index}";
                    var number = index + 1;
                    var email = _model.Emails[index];
                    <Field @key="email" Orientation="FieldOrientation.Horizontal" data-invalid="@Invalid(() => email.Address)">
                        <FieldContent>
                            <InputGroup>
                                <InputGroupInput id="@id" Type="email" Value="@email.Address"
                                                 ValueChanged="@(value => Change(() => email.Address = value ?? ""))"
                                                 aria-invalid="@Invalid(() => email.Address)" placeholder="name@example.com" />
                            </InputGroup>
                            <FieldError Errors="@Errors(() => email.Address)" />
                        </FieldContent>
                    </Field>
                }
            </FieldGroup>
        </FieldSet>
        """;

    public const string ArrayAdd = """
        <Button Type="ButtonType.Button" Variant="ButtonVariant.Outline" Size="ButtonSize.Sm"
                @onclick="@(() => Change(() => _model.Emails.Add(new EmailAddress())))" Disabled="@(_model.Emails.Count >= 5)">
            Add Email Address
        </Button>
        """;

    public const string ArrayRemove = """
        @if (_model.Emails.Count > 1)
        {
            <InputGroupAddon Align="InputGroupAddonAlign.InlineEnd">
                <InputGroupButton Type="ButtonType.Button" Variant="ButtonVariant.Ghost" Size="InputGroupButtonSize.IconXs"
                                  @onclick="@(() => Change(() => _model.Emails.Remove(email)))" aria-label="@($"Remove email {number}")">
                    <svg>...</svg>
                </InputGroupButton>
            </InputGroupAddon>
        }
        """;
}
