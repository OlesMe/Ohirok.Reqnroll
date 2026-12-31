Feature: Ohirok plugins together with ReportPortal.Reqnroll

Scenario: The binding invoker chain wraps ReportPortal's invoker
	Then the binding invoker chain ends with SafeBindingInvoker under the Ohirok links

@retry:2
Scenario: Retry works next to ReportPortal, and its hooks run
	Given a step that fails on its first attempt
	Then the OnRetry hook has run

Scenario: XFail works next to ReportPortal, and its hooks run
	# #xfail:InvalidOperationException
	Given a step that throws InvalidOperationException
	Then the OnXFail hook has run

Scenario: What the plugins write to the output reaches ReportPortal
	# #retry:2
	Given a step that fails every other time
	Then ReportPortal has received "[Retry]"
	# #xfail:InvalidOperationException
	Given a step that throws InvalidOperationException
	Then ReportPortal has received "Expected failure hit: InvalidOperationException: expected failure"
