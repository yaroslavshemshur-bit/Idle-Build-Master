param()
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$bots = Join-Path $root 'Tools/Bots'
$work = Join-Path $bots 'obj/PowerExperiment'
$game = Join-Path $root 'Unity Project [Idle build master]/IdleRPGBuildMaster/Assets/Project/Scripts'
New-Item -ItemType Directory -Force $work | Out-Null
function WriteVariant($file, $match, $replacement) {
    $source = [IO.File]::ReadAllText((Join-Path "$game/Application" $file))
    if ($source.Split($match, [StringSplitOptions]::None).Count -ne 2) { throw "Patch point changed in $file" }
    [IO.File]::WriteAllText((Join-Path $work $file), $source.Replace($match,$replacement))
}
Copy-Item -LiteralPath (Join-Path "$game/Application" 'CombatTimeline.cs') -Destination (Join-Path "$work" 'CombatTimeline.cs') -Force
WriteVariant 'EffectLifetimeController.cs' 'bool sourcePresent = false, ownerPresent = false;' @"
int cap = effectId.Value == "P013.str" ? LabCap("IBM_TEST_P013_CAP") : effectId.Value == "P020.debuff" ? LabCap("IBM_TEST_P020_CAP") : 0;
            static int LabCap(string key) => int.TryParse(Environment.GetEnvironmentVariable(key), out int value) ? value : 0;
            if (cap > 0)
            {
                int count = 0;
                foreach (var active in draft.Effects)
                    if (active.OwnerActorId == ownerActorId && active.DefinitionId == effectId && ++count >= cap) return active;
            }
            bool sourcePresent = false, ownerPresent = false;
"@
WriteVariant 'CatalogCombatStatsProvider.cs' 'return actor.IsHero ? _resolveHero.Value(combat).ResolveDerived() : _enemy is ICombatStateStatsProvider live ? live.Resolve(actor, combat) : _enemy.Resolve(actor);' @"
if (actor.IsHero)
            {
                var hero = _resolveHero.Value(combat).ResolveDerived();
                if (Environment.GetEnvironmentVariable("IBM_TEST_STACK_COST") != "accuracy") return hero;
                int count = 0;
                foreach (var e in combat.Effects)
                {
                    if (e.SourceActorId != actor.InstanceId) continue;
                    var id = e.DefinitionId.Value;
                    if (id is "P013.str" or "P020.debuff" or "P033.art" or "P048.art" or "P063.art" or "P078.art" or "P093.art" or "P037.art" or "P052.art" or "P067.art" or "P082.art" or "P097.art") count++;
                }
                return new DerivedStats(hero.MinDamage, hero.MaxDamage, hero.MaxHp, hero.Block,
                    hero.Accuracy.Multiply(ResetRules.Pow(GameNumber.Create(85,-2),count)),hero.Evasion,hero.RegenPerSecond,hero.AttacksPerSecond);
            }
            var s = _enemy is ICombatStateStatsProvider live ? live.Resolve(actor, combat) : _enemy.Resolve(actor);
            if (double.TryParse(Environment.GetEnvironmentVariable("IBM_TEST_HP_FLOOR"), out double floor) && floor > 0 && combat.Effects.Exists(x => x.OwnerActorId == actor.InstanceId && x.DefinitionId.Value == "P020.debuff"))
            {
                var hp = GameNumber.Max(s.MaxHp, _enemy.Resolve(actor).MaxHp.Multiply(ResetRules.FromDouble(floor)));
                s = new DerivedStats(s.MinDamage, s.MaxDamage, hp, s.Block, s.Accuracy, s.Evasion, s.RegenPerSecond, s.AttacksPerSecond);
            }
            if (!double.TryParse(Environment.GetEnvironmentVariable("IBM_TEST_CADENCE"), out double cadence) || cadence <= 0 || cadence == 1) return s;
            var factor = ResetRules.FromDouble(cadence);
            return new DerivedStats(s.MinDamage.Divide(factor), s.MaxDamage.Divide(factor), s.MaxHp, s.Block, s.Accuracy, s.Evasion, s.RegenPerSecond, s.AttacksPerSecond * cadence);
"@
WriteVariant 'ResetProgression.cs' 'var firstLevel=(tuning??ResetTuning.Baseline).Number("effect.exp");' @"
var basis=GameNumber.Create(15,-1);
            string variant=Environment.GetEnvironmentVariable("IBM_TEST_EXP");
            if(variant=="legacy") return Pow(basis,level);
            if(variant=="soft") return Pow(basis,Math.Min(level,8)).Multiply(Pow(GameNumber.Create(125,-2),Math.Max(0,level-8)));
            if(variant=="linear") return level<=4?Pow(basis,level):Pow(basis,4).Multiply(GameNumber.FromInt64(level).Divide(GameNumber.FromInt64(4)));
            var firstLevel=(tuning??ResetTuning.Baseline).Number("effect.exp");
"@
$project = [IO.File]::ReadAllText((Join-Path $bots 'Bots.csproj')).Replace('../../Unity Project','../../../../Unity Project').Replace('<Compile Include="$(GameSources)/Application/**/*.cs" />','<Compile Include="$(GameSources)/Application/**/*.cs" Exclude="$(GameSources)/Application/ResetProgression.cs;$(GameSources)/Application/CombatTimeline.cs;$(GameSources)/Application/EffectLifetimeController.cs;$(GameSources)/Application/CatalogCombatStatsProvider.cs" /><Compile Include="../../*.cs" />')
$file = Join-Path $work 'Lab.csproj'
[IO.File]::WriteAllText($file,$project)
dotnet build $file -v:q
if ($LASTEXITCODE) { throw 'Lab compilation failed' }

