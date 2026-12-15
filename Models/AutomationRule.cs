using System;
using System.Collections.Generic;

namespace CareCurator.Models;

public partial class AutomationRule
{
    public long RuleId { get; set; }

    public string RuleName { get; set; } = null!;

    public string TriggerEvent { get; set; } = null!;

    public string ActionExpression { get; set; } = null!;
}
