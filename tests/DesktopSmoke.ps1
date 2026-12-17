# Windows UI Automation drives only the WPF process launched by this test.
param([string]$ClientExe, [string]$ConnectionString, [string]$Email)
$ErrorActionPreference='Stop'
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes
$env:ConnectionStrings__Club=$ConnectionString
$password=[Console]::ReadLine()
$process=Start-Process -FilePath $ClientExe -ArgumentList '--setup' -PassThru
$desktop=[Windows.Automation.AutomationElement]::RootElement
function FindElement($parent,$property,$value,$scope='Descendants') {
    $filter=[Windows.Automation.PropertyCondition]::new($property,$value)
    $parent.FindFirst([Windows.Automation.TreeScope]::$scope,$filter)
}
function WindowByTitle($title) {
    $filter=[Windows.Automation.PropertyCondition]::new([Windows.Automation.AutomationElement]::ProcessIdProperty,[int]$process.Id)
    foreach ($top in $desktop.FindAll([Windows.Automation.TreeScope]::Children,$filter)) {
        if ($top.Current.Name -eq $title) { return $top }
        $child=FindElement $top ([Windows.Automation.AutomationElement]::NameProperty) $title
        if ($child -and $child.Current.ControlType -eq [Windows.Automation.ControlType]::Window) { return $child }
    }
}
function WaitElement([scriptblock]$get,[string]$label) {
    for ($i=0; $i -lt 60; $i++) {
        if ($process.HasExited) { throw "WPF exited before $label" }
        $found=& $get
        if ($found -and $found.Current.IsEnabled -and !$found.Current.IsOffscreen) { return $found }
        Start-Sleep -Milliseconds 150
    }
    $filter=[Windows.Automation.PropertyCondition]::new([Windows.Automation.AutomationElement]::ProcessIdProperty,[int]$process.Id)
    foreach ($top in $desktop.FindAll([Windows.Automation.TreeScope]::Children,$filter)) {
        foreach ($item in $top.FindAll([Windows.Automation.TreeScope]::Descendants,[Windows.Automation.Condition]::TrueCondition)) {
            if (!$item.Current.IsOffscreen -and !$item.Current.IsPassword) { Write-Host ($item.Current.AutomationId + " | " + $item.Current.Name) }
        }
    }
    throw "WPF did not show $label"
}
function ById($root,$id) {
    WaitElement { FindElement $root ([Windows.Automation.AutomationElement]::AutomationIdProperty) $id } $id
}
function ByName($root,$name) {
    WaitElement { FindElement $root ([Windows.Automation.AutomationElement]::NameProperty) $name } $name
}
function Fill($root,$id,$value) {
    $element=ById $root $id
    $element.GetCurrentPattern([Windows.Automation.ValuePattern]::Pattern).SetValue($value)
}
function Click($element) {
    $element.GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern).Invoke()
}
try {
    $main=WaitElement { WindowByTitle 'Тело мечты' } 'главное окно'
    $null=WaitElement {
        $login=FindElement $main ([Windows.Automation.AutomationElement]::AutomationIdProperty) 'LoginButton'
        if ($login -and $login.Current.IsEnabled) { $login }
    } 'завершение настройки'
    $resize=$main.GetCurrentPattern([Windows.Automation.TransformPattern]::Pattern)
    $resize.Resize(550,510)
    Click (ByName $main 'Я впервые в клубе')
    $form=WaitElement { WindowByTitle 'Регистрация нового клиента' } 'новая регистрация'
    if (FindElement $form ([Windows.Automation.AutomationElement]::AutomationIdProperty) 'LinkCode') { throw 'Unexpected code field' }
    Click (ByName $form 'Отмена')
    Click (ByName $main 'Я уже посещал клуб')
    $form=WaitElement { WindowByTitle 'Доступ к моей карточке' } 'регистрация по карточке'
    $null=ById $form LinkCode
    Click (ById $form Submit)
    $null=ByName $form 'Введите шестизначный код из вашей карточки.'
    Click (ByName $form 'Отмена')
    Fill $main LoginEmail $Email
    Fill $main LoginPassword $password
    Click (ById $main LoginButton)
    Click (ByName $main '＋ Добавить клиента')
    $dialog=WaitElement { WindowByTitle 'Новая карточка' } 'создание карточки'
    Fill $dialog LastName 'ПроверкаОкна'
    Fill $dialog FirstName 'Тест'
    Fill $dialog Phone '+79000000088'
    Click (ById $dialog Submit)
    Click (ByName $main '＋ Отметить визит')
    $dialog=WaitElement { WindowByTitle 'Регистрация посещения' } 'регистрация посещения'
    Fill $dialog SinglePrice '350,50'
    Click (ById $dialog Submit)
    $null=WaitElement {
        $grid=FindElement $main ([Windows.Automation.AutomationElement]::AutomationIdProperty) 'Visits'
        if ($grid -and $grid.GetCurrentPattern([Windows.Automation.GridPattern]::Pattern).Current.RowCount -eq 1) { $grid }
    } 'строка посещения'
    Click (ById $main BackButton)
    Fill $main Search '000-00-88'
    $null=WaitElement {
        $grid=FindElement $main ([Windows.Automation.AutomationElement]::AutomationIdProperty) 'ClientList'
        if ($grid -and $grid.GetCurrentPattern([Windows.Automation.GridPattern]::Pattern).Current.RowCount -eq 1) { $grid }
    } 'поиск по телефону'
    Click (ById $main SortButton)
    $resize.Resize(1100,700)
    Click (ById $main NavReport)
    $null=ByName $main 'Разовых'
    Write-Host 'OK  WPF: вход, создание карточки, разовый визит, поиск, сортировка и отчет.'
} finally {
    if (!$process.HasExited) {
        $null=$process.CloseMainWindow()
        if (!$process.WaitForExit(2500)) { $process.Kill() }
    }
}



