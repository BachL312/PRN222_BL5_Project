param([string]$BaseUrl = 'http://localhost:5285')
$ErrorActionPreference = 'Stop'
$script:Checks = 0
function Assert-Page([string]$Path, $Session) {
    $r = Invoke-WebRequest -UseBasicParsing -Uri ($BaseUrl + $Path) -WebSession $Session
    if ($r.StatusCode -ne 200 -or $r.Content -match 'DeveloperExceptionPage') { throw "Failed page: $Path" }
    $script:Checks++; Write-Output "PASS GET $Path"
    return $r
}
function Get-Token($Page) {
    $match = [regex]::Match($Page.Content, 'name="__RequestVerificationToken"[^>]*value="([^"]+)"')
    if (!$match.Success) { throw 'Missing antiforgery token' }
    return [Net.WebUtility]::HtmlDecode($match.Groups[1].Value)
}
function Login([string]$Email, [string]$Password, [string]$ExpectedPath) {
    $session = New-Object Microsoft.PowerShell.Commands.WebRequestSession
    $page = Invoke-WebRequest -UseBasicParsing -Uri "$BaseUrl/Account/Login" -WebSession $session
    $response = Invoke-WebRequest -UseBasicParsing -Uri "$BaseUrl/Account/Login" -Method Post -WebSession $session -Body @{
        Email=$Email; Password=$Password; __RequestVerificationToken=(Get-Token $page)
    }
    if ($response.Content -notmatch 'action="/Account/Logout"') { throw "Login failed: $Email" }
    $responseUri = if ($response.BaseResponse.PSObject.Properties['ResponseUri']) {
        $response.BaseResponse.ResponseUri
    } else {
        $response.BaseResponse.RequestMessage.RequestUri
    }
    if ($responseUri.AbsolutePath -ne $ExpectedPath) {
        throw "Login for $Email opened $($responseUri.AbsolutePath), expected $ExpectedPath."
    }
    return $session
}
function Post-Form([string]$Path, $Session, $Page, [hashtable]$Body) {
    $Body['__RequestVerificationToken'] = Get-Token $Page
    return Invoke-WebRequest -UseBasicParsing -Uri ($BaseUrl + $Path) -Method Post -WebSession $Session -Body $Body
}
$guest = New-Object Microsoft.PowerShell.Commands.WebRequestSession
foreach ($path in @('/', '/Courts', '/Courts/Details/1', '/Courts/Facility/1', '/Account/Login', '/Account/Register')) { $null = Assert-Page $path $guest }
$customer = Login 'customer@demo.local' 'DemoCustomer!2026' '/'
foreach ($path in @('/Account/Profile','/Account/Password','/Bookings','/Bookings/Create?courtId=1','/Applications','/Applications/Create','/Applications/Details/1','/Complaints','/Complaints/Create?facilityId=1')) {
    # The seeded application belongs to Owner, so it is intentionally excluded here.
    if ($path -ne '/Applications/Details/1') { $null = Assert-Page $path $customer }
}
$day = (Get-Date).AddDays(2).ToString('yyyy-MM-dd')
$create = Invoke-WebRequest -UseBasicParsing -Uri "$BaseUrl/Bookings/Create?courtId=1" -WebSession $customer
$preview = Post-Form '/Bookings/Preview' $customer $create @{ CourtId='1'; Start="${day}T08:00"; End="${day}T09:00"; walkIn='false' }
if ($preview.Content -notmatch 'action="/Bookings/Create"') { throw 'Preview form missing' }
$details = Post-Form '/Bookings/Create' $customer $preview @{ CourtId='1'; Start="${day}T08:00"; End="${day}T09:00"; walkIn='false'; Note='HTTP smoke demo' }
$id = [regex]::Match($details.Content, 'name="BookingId"[^>]*value="(\d+)"').Groups[1].Value
if (!$id) { throw 'Booking details did not render deposit form' }
$null = Assert-Page "/Bookings/Details/$id" $customer
$null = Assert-Page "/Bookings/Cancel/$id" $customer
$null = Assert-Page "/Bookings/Reschedule/$id" $customer
$details = Post-Form '/Bookings/Deposit' $customer $details @{ BookingId=$id; Amount='30000'; Method='BankTransfer'; Reference=('HTTP-' + [guid]::NewGuid().ToString('N')) }
$owner = Login 'owner@demo.local' 'DemoOwner!2026' '/Owner/Facilities'
foreach ($path in @('/Operations','/Operations?calendar=true','/Operations?status=PendingVerification','/Operations/Create?courtId=1','/Owner/Facilities','/Owner/Facilities/Details/1','/Applications/Details/1')) { $null = Assert-Page $path $owner }
$opDetails = Invoke-WebRequest -UseBasicParsing -Uri "$BaseUrl/Bookings/Details/$id" -WebSession $owner
$paymentId = [regex]::Match($opDetails.Content, 'name="paymentId"[^>]*value="(\d+)"').Groups[1].Value
$opDetails = Post-Form '/Operations/Verify' $owner $opDetails @{ id=$id; paymentId=$paymentId; accept='true' }
if ($opDetails.Content -notmatch 'action="/Operations/Operate"') { throw 'Confirmed booking does not show operations' }
$cancel = Invoke-WebRequest -UseBasicParsing -Uri "$BaseUrl/Bookings/Cancel/$id" -WebSession $customer
$null = Post-Form '/Bookings/Cancel' $customer $cancel @{ id=$id; reason='HTTP smoke demo cancellation'; asOperator='false' }
$refund = Invoke-WebRequest -UseBasicParsing -Uri "$BaseUrl/Bookings/Details/$id" -WebSession $owner
$null = Post-Form '/Operations/Refund' $owner $refund @{ BookingId=$id; RelatedPaymentId=$paymentId; Amount='30000'; Method='BankTransfer'; Reference=('HTTP-REF-' + [guid]::NewGuid().ToString('N')) }
$complaintForm = Invoke-WebRequest -UseBasicParsing -Uri "$BaseUrl/Complaints/Create?facilityId=1" -WebSession $customer
$null = Post-Form '/Complaints/Create' $customer $complaintForm @{ FacilityId='1'; BookingId=$id; Title='HTTP smoke demo'; Description='Kiểm tra giao diện theo dõi khiếu nại.' }
$admin = Login 'admin@demo.local' 'DemoAdmin!2026' '/Admin'
foreach ($path in @('/Admin','/Admin/Users','/Admin/UserDetails/1','/Admin/Applications','/Admin/Application/1','/Admin/Facilities','/Admin/Facility/1','/Admin/Categories','/Admin/Complaints','/Admin/Complaint/1','/Admin/Audit','/Admin/Settings')) { $null = Assert-Page $path $admin }
$staff = Login 'staff@demo.local' 'DemoStaff!2026' '/Operations'
$null = Assert-Page '/Operations' $staff
try { $null = Invoke-WebRequest -UseBasicParsing -Uri "$BaseUrl/Admin" -WebSession $staff; throw 'Staff accessed admin' }
catch [System.Net.WebException] { if ([int]$_.Exception.Response.StatusCode -ne 403) { throw }; Write-Output 'PASS staff denied admin (403)' }
try { $null = Invoke-WebRequest -UseBasicParsing -Uri "$BaseUrl/Account/Logout" -Method Post -WebSession $customer; throw 'Missing antiforgery token accepted' }
catch [System.Net.WebException] { if ([int]$_.Exception.Response.StatusCode -ne 400) { throw }; Write-Output 'PASS missing antiforgery token denied (400)' }
Write-Output "$script:Checks pages passed, plus booking/deposit/verification/cancel/refund HTTP forms and authorization checks."
