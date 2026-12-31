@warehouse
Feature: Shared feature

  # The warehouse is filled for all scenarios #once
  Background:
    Given the warehouse is filled
    # #retry:2
    And the warehouse is counted at the second try

  Scenario Outline: Every scenario reads what was made once
    Then the feature was opened once
    And the warehouse was filled once
    And 100 items were counted

    Examples:
      | row |
      | 1   |
      | 2   |
      | 3   |
      | 4   |
      | 5   |
      | 6   |

  Scenario: A scenario cannot write into the shared context
    When the scenario writes into the shared context of the feature
    Then the write is refused for 'the feature "Shared feature"'

  Scenario: A scenario outside a rule has no rule context
    Then asking for the rule context fails

  @refunds
  Rule: Refunds

    # A paid order for the rule #once
    Background:
      Given an order is paid

    Scenario Outline: Every scenario of the rule reads what was made once
      Then the rule "Refunds" was opened once
      And the order was paid once
      And the rule knows 100 items of its feature

      Examples:
        | row |
        | 1   |
        | 2   |
        | 3   |
        | 4   |

    Scenario: A scenario cannot write into the context of its rule
      When the scenario writes into the context of the rule
      Then the write is refused for 'the rule "Refunds"'

  Rule: Deliveries

    Scenario: Another rule has a context of its own
      Then the rule "Deliveries" was opened once
      And the rule context has no order

    Scenario: A hook with a filter runs only for its tag
      Then the hook for "@refunds" did not run for "Deliveries"
